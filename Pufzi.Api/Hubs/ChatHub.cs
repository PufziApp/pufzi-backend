using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pufzi.Api.Hubs.Messaging;
using Pufzi.Data.Database.Entities;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Hubs;

[Authorize]
internal sealed class ChatHub : Hub<IChatHubClient>
{
    private readonly ChatConnectionIdentityResolver
        _identityResolver;

    private readonly IChatConnectionRegistry
        _connectionRegistry;

    private readonly IChatAccessService
        _chatAccessService;

    private readonly ChatTypingService
        _typingService;

    public ChatHub(
        ChatConnectionIdentityResolver identityResolver,
        IChatConnectionRegistry connectionRegistry,
        IChatAccessService chatAccessService,
        ChatTypingService typingService)
    {
        _identityResolver = identityResolver;
        _connectionRegistry = connectionRegistry;
        _chatAccessService = chatAccessService;
        _typingService = typingService;
    }

    public override async Task OnConnectedAsync()
    {
        var cancellationToken =
            Context.ConnectionAborted;

        try
        {
            var identity =
                await _identityResolver.ResolveAsync(
                    Context,
                    cancellationToken);

            if (!_connectionRegistry.TryRegister(
                identity,
                Context.Abort))
            {
                AbortConnection();

                return;
            }

            await Groups.AddToGroupAsync(
                identity.ConnectionId,
                ChatHubGroups.User(identity.UserId),
                cancellationToken);

            await Groups.AddToGroupAsync(
                identity.ConnectionId,
                ChatHubGroups.Session(
                    identity.UserId,
                    identity.SessionId),
                cancellationToken);

            await Groups.AddToGroupAsync(
                identity.ConnectionId,
                ChatHubGroups.Actor(identity),
                cancellationToken);

            await base.OnConnectedAsync();
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or
                ArgumentException or
                KeyNotFoundException)
        {
            AbortConnection();
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            AbortConnection();
        }
        catch
        {
            AbortConnection();

            throw;
        }
    }

    public override async Task OnDisconnectedAsync(
        Exception? exception)
    {
        try
        {
            _connectionRegistry.RemoveConnection(
                Context.ConnectionId);

            await _typingService.CleanupConnectionAsync(
                Context.ConnectionId);
        }
        finally
        {
            await base.OnDisconnectedAsync(exception);
        }
    }

    public async Task JoinConversation(
        Guid conversationId)
    {
        ValidateConversationId(conversationId);

        var connection =
            _connectionRegistry.GetConnection(
                Context.ConnectionId);

        if (connection is null)
        {
            AbortConnection();

            throw new HubException(
                "Conexiunea nu mai este activă.");
        }

        if (connection.Subscriptions.Count >=
                ChatConnectionRegistry.MaximumSubscriptionsPerConnection &&
            !connection.Subscriptions.Any(x =>
                x.ConversationId == conversationId))
        {
            throw new HubException(
                "CONVERSATION_SUBSCRIPTION_LIMIT_REACHED");
        }

        var identity = connection.Identity;

        var cancellationToken =
            Context.ConnectionAborted;

        var subscribed = false;

        try
        {
            var participant =
                await RequireParticipantAsync(
                    identity,
                    conversationId,
                    cancellationToken);

            var subscription =
                new ChatConversationSubscription
                {
                    ConversationId = conversationId,

                    ParticipantId = participant.Id,

                    ParticipantJoinedAt =
                        participant.JoinedAt,

                    VisibleFromSequence =
                        participant.VisibleFromSequence,

                    SubscribedAt = DateTime.UtcNow
                };

            if (!_connectionRegistry.TrySubscribe(
                    Context.ConnectionId,
                    subscription))
            {
                throw new HubException(
                    "Abonamentul nu a putut fi înregistrat.");
            }

            subscribed = true;

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                ChatHubGroups.Conversation(
                    conversationId),
                cancellationToken);

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                ChatHubGroups.Participant(
                    conversationId,
                    participant.Id),
                cancellationToken);

            var currentParticipant =
                await RequireParticipantAsync(
                    identity,
                    conversationId,
                    cancellationToken);

            var currentSubscription =
                _connectionRegistry
                    .GetConnection(Context.ConnectionId)?
                    .Subscriptions
                    .FirstOrDefault(x =>
                        x.ConversationId ==
                            conversationId);

            if (currentSubscription is null ||
                !MatchesSubscription(
                    currentParticipant,
                    currentSubscription) ||
                !MatchesSubscription(
                    currentParticipant,
                    subscription))
            {
                throw new HubException(
                    "Accesul la conversație s-a modificat.");
            }
        }
        catch (KeyNotFoundException)
        {
            if (subscribed)
            {
                AbortConnection();
            }
            else
            {
                await RemoveConversationSubscriptionAsync(
                    conversationId);
            }

            throw new HubException(
                "Conversația nu este disponibilă.");
        }
        catch (UnauthorizedAccessException)
        {
            AbortConnection();

            throw new HubException(
                "Sesiunea sau contextul conexiunii nu mai este valid.");
        }
        catch
        {
            AbortConnection();

            throw;
        }
    }

    public async Task LeaveConversation(
        Guid conversationId)
    {
        ValidateConversationId(conversationId);

        await RemoveConversationSubscriptionAsync(
            conversationId);
    }

    public async Task StartTyping(
        Guid conversationId)
    {
        ValidateConversationId(conversationId);

        await _typingService.StartTypingAsync(
            Context.ConnectionId,
            conversationId,
            Context.ConnectionAborted);
    }

    public async Task StopTyping(
        Guid conversationId)
    {
        ValidateConversationId(conversationId);

        await _typingService.StopTypingAsync(
            Context.ConnectionId,
            conversationId,
            Context.ConnectionAborted);
    }

    private async Task<ConversationParticipant>
        RequireParticipantAsync(
            ChatConnectionIdentity identity,
            Guid conversationId,
            CancellationToken cancellationToken)
    {
        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    identity.ToActorContext(),
                    conversationId,
                    cancellationToken);

        if (participant.ConversationId !=
                conversationId ||
            participant.UserId != identity.UserId ||
            participant.BusinessMembershipId !=
                identity.BusinessMembershipId)
        {
            throw new UnauthorizedAccessException(
                "Participantul nu corespunde identității conexiunii.");
        }

        return participant;
    }

    private async Task
    RemoveConversationSubscriptionAsync(
        Guid conversationId)
    {
        var subscription =
            _connectionRegistry.RemoveSubscription(
                Context.ConnectionId,
                conversationId);

        try
        {
            if (subscription is null)
            {
                return;
            }

            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                ChatHubGroups.Participant(
                    conversationId,
                    subscription.ParticipantId),
                Context.ConnectionAborted);

            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                ChatHubGroups.Conversation(
                    conversationId),
                Context.ConnectionAborted);
        }
        catch
        {
            AbortConnection();

            throw;
        }
        finally
        {
            await _typingService.CleanupConversationAsync(
                Context.ConnectionId,
                conversationId);
        }
    }

    private static bool MatchesSubscription(
        ConversationParticipant participant,
        ChatConversationSubscription subscription)
    {
        return participant.ConversationId ==
                   subscription.ConversationId &&
               participant.Id ==
                   subscription.ParticipantId &&
               participant.JoinedAt ==
                   subscription.ParticipantJoinedAt &&
               participant.VisibleFromSequence ==
                   subscription.VisibleFromSequence;
    }

    private static void ValidateConversationId(
        Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new HubException(
                "Identificatorul conversației este invalid.");
        }
    }

    private void AbortConnection()
    {
        _connectionRegistry.RemoveConnection(
            Context.ConnectionId);

        Context.Abort();
    }
}