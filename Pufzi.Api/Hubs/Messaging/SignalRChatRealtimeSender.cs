using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses.Realtime;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class SignalRChatRealtimeSender
    : IChatRealtimeSender
{
    private static readonly TimeSpan SendTimeout =
        TimeSpan.FromSeconds(5);

    private readonly PufziDbContext
        _dbContext;

    private readonly IChatConnectionRegistry
        _connectionRegistry;

    private readonly ChatConnectionAccessValidator
        _accessValidator;

    private readonly ChatAccessRevocationService
        _revocationService;

    private readonly IHubContext<
        ChatHub,
        IChatHubClient> _hubContext;

    public SignalRChatRealtimeSender(
        PufziDbContext dbContext,
        IChatConnectionRegistry connectionRegistry,
        ChatConnectionAccessValidator accessValidator,
        ChatAccessRevocationService revocationService,
        IHubContext<
            ChatHub,
            IChatHubClient> hubContext)
    {
        _dbContext = dbContext;
        _connectionRegistry = connectionRegistry;
        _accessValidator = accessValidator;
        _revocationService = revocationService;
        _hubContext = hubContext;
    }

    public async Task SendAsync(
        ChatOutbox chatEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chatEvent);

        ValidateEvent(chatEvent);

        if (chatEvent.Type ==
            ChatEventType.ConversationAccessRevoked)
        {
            await SendAccessRevokedAsync(
                chatEvent,
                cancellationToken);

            return;
        }

        var conversation =
            await _dbContext.Conversations
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id ==
                        chatEvent.ConversationId,
                    cancellationToken)
            ?? throw new InvalidOperationException(
                "Conversația asociată evenimentului nu există.");

        var messageResponse =
            await GetMessageResponseAsync(
                chatEvent,
                cancellationToken);

        var conversationResponse =
            new ChatConversationEventResponse
            {
                EventId = chatEvent.Id,

                ConversationId =
                    chatEvent.ConversationId,

                OccurredAt = chatEvent.CreatedAt
            };

        var connections =
            _connectionRegistry.GetConnections()
                .Where(x => IsCandidate(
                    x.Identity,
                    conversation))
                .ToArray();

        foreach (var connection in connections)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var identity = connection.Identity;

            var participant =
                await _accessValidator
                    .GetAuthorizedParticipantAsync(
                        identity,
                        conversation.Id,
                        cancellationToken);

            if (participant is null)
            {
                continue;
            }

            if (messageResponse is not null &&
                messageResponse.Sequence <
                    participant.VisibleFromSequence)
            {
                continue;
            }

            if (chatEvent.Type ==
                    ChatEventType.MessagesRead &&
                chatEvent.CreatedAt < participant.JoinedAt)
            {
                continue;
            }

            var currentConnection =
                _connectionRegistry.GetConnection(
                    identity.ConnectionId);

            if (currentConnection is null)
            {
                continue;
            }

            var subscription =
                currentConnection.Subscriptions
                    .FirstOrDefault(x =>
                        x.ConversationId ==
                            conversation.Id);

            if (subscription is not null &&
                !ChatConnectionAccessValidator
                    .MatchesSubscription(
                        participant,
                        subscription))
            {
                _connectionRegistry
                    .TryAbortConnectionForSubscription(
                        identity.ConnectionId,
                        subscription);

                continue;
            }

            var client =
                _hubContext.Clients.Client(
                    identity.ConnectionId);

            var deliveries = new List<Task>();

            if (subscription is not null)
            {
                if (messageResponse is not null)
                {
                    deliveries.Add(
                        SendMessageEventAsync(
                            client,
                            chatEvent.Type,
                            messageResponse));
                }
                else if (chatEvent.Type ==
                    ChatEventType.MessagesRead)
                {
                    deliveries.Add(
                        client.MessagesRead(
                            conversationResponse));
                }
            }

            deliveries.Add(
                client.ConversationUpdated(
                    conversationResponse));

            if (AffectsUnreadCount(chatEvent.Type))
            {
                deliveries.Add(
                    client.UnreadMessageCountChanged());
            }

            await Task.WhenAll(deliveries)
                .WaitAsync(
                    SendTimeout,
                    cancellationToken);
        }
    }

    private async Task<ChatMessageEventResponse?>
        GetMessageResponseAsync(
            ChatOutbox chatEvent,
            CancellationToken cancellationToken)
    {
        if (!IsMessageEvent(chatEvent.Type))
        {
            return null;
        }

        var messageId =
            chatEvent.ChatMessageId.GetValueOrDefault();

        return await _dbContext.ChatMessages
            .AsNoTracking()
            .Where(x =>
                x.Id == messageId &&
                x.ConversationId ==
                    chatEvent.ConversationId)
            .Select(x =>
                new ChatMessageEventResponse
                {
                    EventId = chatEvent.Id,

                    ConversationId =
                        x.ConversationId,

                    MessageId = x.Id,

                    Sequence = x.Sequence,

                    Version = x.Version,

                    OccurredAt =
                        chatEvent.CreatedAt
                })
            .SingleOrDefaultAsync(
                cancellationToken)
            ?? throw new InvalidOperationException(
                "Mesajul asociat evenimentului nu există.");
    }

    private static Task SendMessageEventAsync(
        IChatHubClient client,
        ChatEventType eventType,
        ChatMessageEventResponse response)
    {
        return eventType switch
        {
            ChatEventType.MessageCreated =>
                client.MessageReceived(response),

            ChatEventType.MessageEdited =>
                client.MessageEdited(response),

            ChatEventType.MessageDeleted =>
                client.MessageDeleted(response),

            ChatEventType.MessageReactionAdded =>
                client.MessageReactionChanged(response),

            ChatEventType.MessageReactionRemoved =>
                client.MessageReactionChanged(response),

            _ => throw new InvalidOperationException(
                "Tipul evenimentului nu este asociat unui mesaj.")
        };
    }

    private async Task SendAccessRevokedAsync(
        ChatOutbox chatEvent,
        CancellationToken cancellationToken)
    {
        var data =
            JsonSerializer.Deserialize<
                Dictionary<string, string>>(
                    chatEvent.DataJson)
            ?? throw new InvalidOperationException(
                "Datele evenimentului de revocare sunt invalide.");

        var participantId =
            ReadGuid(data, "participantId");

        var userId =
            ReadGuid(data, "userId");

        Guid? businessMembershipId = null;

        if (data.ContainsKey("businessMembershipId"))
        {
            businessMembershipId =
                ReadGuid(
                    data,
                    "businessMembershipId");
        }

        if (!data.TryGetValue(
                "revokedAt",
                out var revokedAtValue) ||
            !DateTime.TryParseExact(
                revokedAtValue,
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var revokedAt) ||
            revokedAt.Kind != DateTimeKind.Utc)
        {
            throw new InvalidOperationException(
                "Data revocării accesului este invalidă.");
        }

        var response =
            new ChatAccessRevokedEventResponse
            {
                EventId = chatEvent.Id,

                ConversationId =
                    chatEvent.ConversationId,

                ParticipantId = participantId,

                BusinessMembershipId =
                    businessMembershipId,

                RevokedAt = revokedAt
            };

        await _revocationService
            .RevokeConversationAccessAsync(
                userId,
                response,
                cancellationToken);
    }

    private static bool IsCandidate(
        ChatConnectionIdentity identity,
        Conversation conversation)
    {
        if (identity.BusinessId.HasValue)
        {
            return identity.BusinessId ==
                       conversation.BusinessId &&
                   identity.BusinessMembershipId.HasValue;
        }

        return !identity.BusinessMembershipId.HasValue &&
               conversation.Type ==
                   ConversationType.CustomerBusiness &&
               conversation.CustomerUserId ==
                   identity.UserId;
    }

    private static bool IsMessageEvent(
        ChatEventType eventType)
    {
        return eventType is
            ChatEventType.MessageCreated or
            ChatEventType.MessageEdited or
            ChatEventType.MessageDeleted or
            ChatEventType.MessageReactionAdded or
            ChatEventType.MessageReactionRemoved;
    }

    private static bool AffectsUnreadCount(
        ChatEventType eventType)
    {
        return eventType is
            ChatEventType.ConversationCreated or
            ChatEventType.MessageCreated or
            ChatEventType.MessageDeleted or
            ChatEventType.MessagesRead;
    }

    private static Guid ReadGuid(
        IReadOnlyDictionary<string, string> data,
        string key)
    {
        if (!data.TryGetValue(key, out var rawValue) ||
            !Guid.TryParse(rawValue, out var value) ||
            value == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Identificatorul '{key}' este invalid.");
        }

        return value;
    }

    private static void ValidateEvent(
        ChatOutbox chatEvent)
    {
        if (chatEvent.Id == Guid.Empty ||
            chatEvent.ConversationId == Guid.Empty ||
            !Enum.IsDefined(chatEvent.Type) ||
            chatEvent.CreatedAt.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Datele evenimentului Messaging sunt invalide.");
        }

        if (chatEvent.ChatMessageId == Guid.Empty ||
            IsMessageEvent(chatEvent.Type) !=
                chatEvent.ChatMessageId.HasValue)
        {
            throw new ArgumentException(
                "Identificatorul mesajului nu corespunde evenimentului.");
        }
    }
}