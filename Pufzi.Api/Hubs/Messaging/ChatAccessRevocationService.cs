using Microsoft.AspNetCore.SignalR;
using Pufzi.Contracts.Messaging.Responses.Realtime;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatAccessRevocationService
{
    private readonly IChatConnectionRegistry
        _connectionRegistry;

    private readonly ChatConnectionAccessValidator
        _accessValidator;

    private readonly IHubContext<
        ChatHub,
        IChatHubClient> _hubContext;

    public ChatAccessRevocationService(
        IChatConnectionRegistry connectionRegistry,
        ChatConnectionAccessValidator accessValidator,
        IHubContext<
            ChatHub,
            IChatHubClient> hubContext)
    {
        _connectionRegistry = connectionRegistry;
        _accessValidator = accessValidator;
        _hubContext = hubContext;
    }

    public async Task RevalidateConnectionsAsync(
        CancellationToken cancellationToken = default)
    {
        var connections =
            _connectionRegistry.GetConnections();

        foreach (var connection in connections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var identity = connection.Identity;

            var isActive =
                await _accessValidator
                    .IsConnectionActiveAsync(
                        identity,
                        cancellationToken);

            if (!isActive)
            {
                _connectionRegistry.TryAbortConnection(
                    identity.ConnectionId);

                continue;
            }

            foreach (var subscription
                in connection.Subscriptions)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                var isSubscriptionActive =
                    await _accessValidator
                        .IsSubscriptionActiveAsync(
                            identity,
                            subscription,
                            cancellationToken);

                if (isSubscriptionActive)
                {
                    continue;
                }

                if (_connectionRegistry
                    .TryAbortConnectionForSubscription(
                        identity.ConnectionId,
                        subscription))
                {
                    break;
                }
            }
        }
    }

    public async Task RevokeConversationAccessAsync(
        Guid userId,
        ChatAccessRevokedEventResponse response,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(response);

        ValidateRevocation(userId, response);

        var connections =
            _connectionRegistry.GetUserConnections(userId);

        foreach (var connection in connections)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var identity = connection.Identity;

            if (identity.BusinessMembershipId !=
                response.BusinessMembershipId)
            {
                continue;
            }

            if (!await _accessValidator
                    .IsConnectionActiveAsync(
                        identity,
                        cancellationToken))
            {
                _connectionRegistry.TryAbortConnection(
                    identity.ConnectionId);

                continue;
            }

            var participant =
                await _accessValidator
                    .GetAuthorizedParticipantAsync(
                        identity,
                        response.ConversationId,
                        cancellationToken);

            var subscription =
                connection.Subscriptions
                    .FirstOrDefault(x =>
                        x.ConversationId ==
                            response.ConversationId);

            if (participant is not null)
            {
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
                }

                continue;
            }

            if (!await _accessValidator
                    .IsConnectionActiveAsync(
                        identity,
                        cancellationToken))
            {
                _connectionRegistry.TryAbortConnection(
                    identity.ConnectionId);

                continue;
            }

            var currentConnection =
                _connectionRegistry.GetConnection(
                    identity.ConnectionId);

            if (currentConnection is null)
            {
                continue;
            }

            try
            {
                await _hubContext.Clients
                    .Client(identity.ConnectionId)
                    .ConversationAccessRevoked(response)
                    .WaitAsync(
                        TimeSpan.FromSeconds(5),
                        cancellationToken);
            }
            finally
            {
                if (subscription is not null)
                {
                    _connectionRegistry
                        .TryAbortConnectionForSubscription(
                            identity.ConnectionId,
                            subscription);
                }
            }
        }
    }

    private static void ValidateRevocation(
        Guid userId,
        ChatAccessRevokedEventResponse response)
    {
        if (userId == Guid.Empty ||
            response.EventId == Guid.Empty ||
            response.ConversationId == Guid.Empty ||
            response.ParticipantId == Guid.Empty ||
            response.BusinessMembershipId == Guid.Empty ||
            response.RevokedAt.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Datele revocării sunt invalide.");
        }
    }
}