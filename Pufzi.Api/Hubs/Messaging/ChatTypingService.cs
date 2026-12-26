using Microsoft.AspNetCore.SignalR;
using Pufzi.Contracts.Messaging.Responses.Realtime;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatTypingService
{
    private static readonly TimeSpan SendTimeout =
        TimeSpan.FromSeconds(2);

    private readonly ChatTypingRegistry
        _typingRegistry;

    private readonly IChatConnectionRegistry
        _connectionRegistry;

    private readonly ChatConnectionAccessValidator
        _accessValidator;

    private readonly IHubContext<
        ChatHub,
        IChatHubClient> _hubContext;

    private readonly ILogger<ChatTypingService>
        _logger;

    public ChatTypingService(
        ChatTypingRegistry typingRegistry,
        IChatConnectionRegistry connectionRegistry,
        ChatConnectionAccessValidator accessValidator,
        IHubContext<
            ChatHub,
            IChatHubClient> hubContext,
        ILogger<ChatTypingService> logger)
    {
        _typingRegistry = typingRegistry;
        _connectionRegistry = connectionRegistry;
        _accessValidator = accessValidator;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task StartTypingAsync(
        string connectionId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var connection =
            _connectionRegistry.GetConnection(
                connectionId)
            ?? throw new HubException(
                "Conexiunea nu mai este activă.");

        var subscription =
            connection.Subscriptions
                .FirstOrDefault(x =>
                    x.ConversationId ==
                        conversationId)
            ?? throw new HubException(
                "Conversația nu este deschisă.");

        var identity = connection.Identity;

        var participant =
            await _accessValidator
                .GetAuthorizedParticipantAsync(
                    identity,
                    conversationId,
                    cancellationToken);

        if (participant is null ||
            !ChatConnectionAccessValidator
                .MatchesSubscription(
                    participant,
                    subscription))
        {
            _connectionRegistry
                .TryAbortConnectionForSubscription(
                    connectionId,
                    subscription);

            throw new HubException(
                "Accesul la conversație nu mai este valid.");
        }

        cancellationToken
            .ThrowIfCancellationRequested();

        if (!IsCurrentSubscription(
                identity,
                subscription))
        {
            throw new HubException(
                "Abonamentul nu mai este activ.");
        }

        var changes =
            _typingRegistry.StartOrRefresh(
                identity,
                subscription);

        await PublishChangesAsync(
            changes,
            cancellationToken);
    }

    public async Task StopTypingAsync(
        string connectionId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var change =
            _typingRegistry.Stop(
                connectionId,
                conversationId);

        if (change is null)
        {
            return;
        }

        await PublishChangesAsync(
            new[] { change },
            cancellationToken);
    }

    public async Task CleanupConversationAsync(
        string connectionId,
        Guid conversationId)
    {
        var change =
            _typingRegistry.Stop(
                connectionId,
                conversationId);

        if (change is null)
        {
            return;
        }

        await PublishCleanupChangesAsync(
            new[] { change });
    }

    public async Task CleanupConnectionAsync(
        string connectionId)
    {
        var changes =
            _typingRegistry.RemoveConnection(
                connectionId);

        await PublishCleanupChangesAsync(changes);
    }

    public async Task CleanupExpiredAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken
            .ThrowIfCancellationRequested();

        var changes =
            _typingRegistry.RemoveExpired();

        await PublishChangesAsync(
            changes,
            cancellationToken);
    }

    public async Task PublishChangesAsync(
        IReadOnlyList<ChatTypingChange> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        foreach (var change in changes)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            await PublishChangeAsync(
                change,
                cancellationToken);
        }
    }

    private async Task PublishCleanupChangesAsync(
        IReadOnlyList<ChatTypingChange> changes)
    {
        if (changes.Count == 0)
        {
            return;
        }

        using var cancellationSource =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(3));

        try
        {
            await PublishChangesAsync(
                changes,
                cancellationSource.Token);
        }
        catch (OperationCanceledException)
            when (cancellationSource.IsCancellationRequested)
        {
            _logger.LogDebug(
                "Typing cleanup delivery timed out.");
        }
        catch (Exception exception)
        {
            _logger.LogDebug(
                exception,
                "Unable to deliver typing cleanup events.");
        }
    }

    private async Task PublishChangeAsync(
        ChatTypingChange change,
        CancellationToken cancellationToken)
    {
        var validStates =
            new List<ChatTypingState>();

        if (change.IsTyping)
        {
            foreach (var state
                in change.ActiveConnections)
            {
                if (!IsCurrentTypingState(state))
                {
                    continue;
                }

                var participant =
                    await _accessValidator
                        .GetAuthorizedParticipantAsync(
                            state.Identity,
                            change.ConversationId,
                            cancellationToken);

                if (participant is not null &&
                    ChatConnectionAccessValidator
                        .MatchesSubscription(
                            participant,
                            state.Subscription) &&
                    IsCurrentTypingState(state))
                {
                    validStates.Add(state);
                }
            }

            if (validStates.Count == 0)
            {
                return;
            }
        }
        else
        {
            var participant =
                await _accessValidator
                    .GetAuthorizedParticipantAsync(
                        change.OriginIdentity,
                        change.ConversationId,
                        cancellationToken);

            if (participant is null ||
                participant.Id !=
                    change.ParticipantId ||
                participant.JoinedAt !=
                    change.ParticipantJoinedAt)
            {
                return;
            }
        }

        var recipients =
            _connectionRegistry
                .GetConversationConnections(
                    change.ConversationId);

        foreach (var recipient in recipients)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var subscription =
                recipient.Subscriptions
                    .FirstOrDefault(x =>
                        x.ConversationId ==
                            change.ConversationId);

            if (subscription is null ||
                subscription.ParticipantId ==
                    change.ParticipantId)
            {
                continue;
            }

            var participant =
                await _accessValidator
                    .GetAuthorizedParticipantAsync(
                        recipient.Identity,
                        change.ConversationId,
                        cancellationToken);

            if (participant is null ||
                !ChatConnectionAccessValidator
                    .MatchesSubscription(
                        participant,
                        subscription) ||
                !IsCurrentSubscription(
                    recipient.Identity,
                    subscription))
            {
                continue;
            }

            DateTime? expiresAt = null;

            if (change.IsTyping)
            {
                expiresAt =
                    GetCurrentExpiration(validStates);

                if (!expiresAt.HasValue)
                {
                    return;
                }
            }

            var response =
                new ChatTypingEventResponse
                {
                    ConversationId =
                        change.ConversationId,

                    ParticipantId =
                        change.ParticipantId,

                    ParticipantJoinedAt =
                        change.ParticipantJoinedAt,

                    Revision = change.Revision,

                    ExpiresAt = expiresAt
                };

            var client =
                _hubContext.Clients.Client(
                    recipient.Identity.ConnectionId);

            try
            {
                var sendTask = change.IsTyping
                    ? client.TypingStarted(response)
                    : client.TypingStopped(response);

                await sendTask.WaitAsync(
                    SendTimeout,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken
                    .IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogDebug(
                    exception,
                    "Unable to deliver typing event for " +
                    "conversation {ConversationId}.",
                    change.ConversationId);
            }
        }
    }

    private DateTime? GetCurrentExpiration(
        IReadOnlyList<ChatTypingState> states)
    {
        DateTime? expiresAt = null;

        foreach (var state in states)
        {
            if (!IsCurrentTypingState(state))
            {
                continue;
            }

            if (!expiresAt.HasValue ||
                state.ExpiresAt > expiresAt.Value)
            {
                expiresAt = state.ExpiresAt;
            }
        }

        return expiresAt;
    }

    private bool IsCurrentTypingState(
        ChatTypingState state)
    {
        return _typingRegistry.IsCurrent(state) &&
               IsCurrentSubscription(
                   state.Identity,
                   state.Subscription);
    }

    private bool IsCurrentSubscription(
        ChatConnectionIdentity identity,
        ChatConversationSubscription subscription)
    {
        var connection =
            _connectionRegistry.GetConnection(
                identity.ConnectionId);

        return connection is not null &&
               ReferenceEquals(
                   connection.Identity,
                   identity) &&
               connection.Subscriptions.Any(x =>
                   ReferenceEquals(
                       x,
                       subscription));
    }
}