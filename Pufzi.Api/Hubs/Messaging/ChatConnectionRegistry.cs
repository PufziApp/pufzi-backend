namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConnectionRegistry
    : IChatConnectionRegistry
{
    private const int MaximumConnectionsPerUser = 10;

    private const int MaximumConnectionsPerSession = 3;

    private const int MaximumTotalConnections = 5000;

    internal const int MaximumSubscriptionsPerConnection = 50;

    private readonly object _syncRoot = new();

    private readonly Dictionary<string, ConnectionState>
        _connections = new(StringComparer.Ordinal);

    public bool TryRegister(
        ChatConnectionIdentity identity,
        Action abortConnection)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(abortConnection);

        ValidateIdentity(identity);

        lock (_syncRoot)
        {
            if (_connections.Count >=
                    MaximumTotalConnections ||
                _connections.ContainsKey(
                    identity.ConnectionId))
            {
                return false;
            }

            var userConnectionCount =
                _connections.Values.Count(x =>
                    x.Identity.UserId == identity.UserId);

            if (userConnectionCount >=
                MaximumConnectionsPerUser)
            {
                return false;
            }

            var sessionConnectionCount =
                _connections.Values.Count(x =>
                    x.Identity.UserId == identity.UserId &&
                    x.Identity.SessionId == identity.SessionId);

            if (sessionConnectionCount >=
                MaximumConnectionsPerSession)
            {
                return false;
            }

            return _connections.TryAdd(
                identity.ConnectionId,
                new ConnectionState(
                    identity,
                    abortConnection));
        }
    }

    public ChatConnectionSnapshot? GetConnection(
        string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        lock (_syncRoot)
        {
            return _connections.TryGetValue(
                connectionId,
                out var state)
                    ? CreateSnapshot(state)
                    : null;
        }
    }

    public ChatConnectionSnapshot? RemoveConnection(
        string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        lock (_syncRoot)
        {
            return _connections.Remove(
                connectionId,
                out var state)
                    ? CreateSnapshot(state)
                    : null;
        }
    }

    public bool TryAbortConnection(
        string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        Action abortConnection;

        lock (_syncRoot)
        {
            if (!_connections.Remove(
                    connectionId,
                    out var state))
            {
                return false;
            }

            abortConnection = state.AbortConnection;
        }

        abortConnection();

        return true;
    }

    public bool TryAbortConnectionForSubscription(
        string connectionId,
        ChatConversationSubscription expectedSubscription)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        ArgumentNullException.ThrowIfNull(
            expectedSubscription);

        Action abortConnection;

        lock (_syncRoot)
        {
            if (!_connections.TryGetValue(
                    connectionId,
                    out var state))
            {
                return false;
            }

            if (!state.Subscriptions.TryGetValue(
                    expectedSubscription.ConversationId,
                    out var currentSubscription) ||
                !ReferenceEquals(
                    currentSubscription,
                    expectedSubscription))
            {
                return false;
            }

            _connections.Remove(connectionId);

            abortConnection = state.AbortConnection;
        }

        abortConnection();

        return true;
    }

    public bool TrySubscribe(
        string connectionId,
        ChatConversationSubscription subscription)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        ArgumentNullException.ThrowIfNull(subscription);

        ValidateSubscription(subscription);

        lock (_syncRoot)
        {
            if (!_connections.TryGetValue(
                    connectionId,
                    out var state))
            {
                return false;
            }

            if (state.Subscriptions.TryGetValue(
                    subscription.ConversationId,
                    out var existing))
            {
                if (existing.ParticipantId !=
                        subscription.ParticipantId ||
                    existing.ParticipantJoinedAt !=
                        subscription.ParticipantJoinedAt ||
                    existing.VisibleFromSequence !=
                        subscription.VisibleFromSequence)
                {
                    return false;
                }

                return true;
            }

            if (state.Subscriptions.Count >=
                MaximumSubscriptionsPerConnection)
            {
                return false;
            }

            state.Subscriptions.Add(
                subscription.ConversationId,
                subscription);

            return true;
        }
    }

    public ChatConversationSubscription?
        RemoveSubscription(
            string connectionId,
            Guid conversationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        ValidateId(
            conversationId,
            nameof(conversationId));

        lock (_syncRoot)
        {
            if (!_connections.TryGetValue(
                    connectionId,
                    out var state))
            {
                return null;
            }

            return state.Subscriptions.Remove(
                conversationId,
                out var subscription)
                    ? subscription
                    : null;
        }
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetConnections()
    {
        return FindConnections(_ => true);
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetUserConnections(Guid userId)
    {
        ValidateId(
            userId,
            nameof(userId));

        return FindConnections(state =>
            state.Identity.UserId == userId);
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetSessionConnections(
            Guid userId,
            Guid sessionId)
    {
        ValidateId(
            userId,
            nameof(userId));

        ValidateId(
            sessionId,
            nameof(sessionId));

        return FindConnections(state =>
            state.Identity.UserId == userId &&
            state.Identity.SessionId == sessionId);
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetCustomerConnections(Guid userId)
    {
        ValidateId(
            userId,
            nameof(userId));

        return FindConnections(state =>
            state.Identity.UserId == userId &&
            !state.Identity.BusinessId.HasValue &&
            !state.Identity.BusinessMembershipId.HasValue);
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetBusinessMemberConnections(
            Guid businessId,
            Guid businessMembershipId)
    {
        ValidateId(
            businessId,
            nameof(businessId));

        ValidateId(
            businessMembershipId,
            nameof(businessMembershipId));

        return FindConnections(state =>
            state.Identity.BusinessId == businessId &&
            state.Identity.BusinessMembershipId ==
                businessMembershipId);
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetConversationConnections(
            Guid conversationId)
    {
        ValidateId(
            conversationId,
            nameof(conversationId));

        return FindConnections(state =>
            state.Subscriptions.ContainsKey(
                conversationId));
    }

    public IReadOnlyList<ChatConnectionSnapshot>
        GetParticipantConnections(
            Guid conversationId,
            Guid participantId)
    {
        ValidateId(
            conversationId,
            nameof(conversationId));

        ValidateId(
            participantId,
            nameof(participantId));

        return FindConnections(state =>
            state.Subscriptions.TryGetValue(
                conversationId,
                out var subscription) &&
            subscription.ParticipantId == participantId);
    }

    private IReadOnlyList<ChatConnectionSnapshot>
        FindConnections(
            Func<ConnectionState, bool> predicate)
    {
        lock (_syncRoot)
        {
            return _connections.Values
                .Where(predicate)
                .Select(CreateSnapshot)
                .ToArray();
        }
    }

    private static ChatConnectionSnapshot
        CreateSnapshot(ConnectionState state)
    {
        return new ChatConnectionSnapshot
        {
            Identity = state.Identity,

            Subscriptions = Array.AsReadOnly(
                state.Subscriptions.Values.ToArray())
        };
    }

    private static void ValidateIdentity(
        ChatConnectionIdentity identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            identity.ConnectionId);

        ValidateId(
            identity.UserId,
            nameof(identity.UserId));

        ValidateId(
            identity.SessionId,
            nameof(identity.SessionId));

        if (identity.BusinessId.HasValue !=
            identity.BusinessMembershipId.HasValue)
        {
            throw new ArgumentException(
                "Contextul conexiunii este inconsistent.",
                nameof(identity));
        }

        if (identity.BusinessId.HasValue)
        {
            ValidateId(
                identity.BusinessId.Value,
                nameof(identity.BusinessId));

            ValidateId(
                identity.BusinessMembershipId!.Value,
                nameof(identity.BusinessMembershipId));
        }

        if (identity.ConnectedAt.Kind !=
            DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Data conectării trebuie să fie UTC.",
                nameof(identity));
        }
    }

    private static void ValidateSubscription(
        ChatConversationSubscription subscription)
    {
        ValidateId(
            subscription.ConversationId,
            nameof(subscription.ConversationId));

        ValidateId(
            subscription.ParticipantId,
            nameof(subscription.ParticipantId));

        if (subscription.VisibleFromSequence < 1)
        {
            throw new ArgumentException(
                "Secvența minimă vizibilă este invalidă.",
                nameof(subscription));
        }

        if (subscription.ParticipantJoinedAt.Kind !=
                DateTimeKind.Utc ||
            subscription.SubscribedAt.Kind !=
                DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Datele abonamentului trebuie să fie UTC.",
                nameof(subscription));
        }

        if (subscription.SubscribedAt <
            subscription.ParticipantJoinedAt)
        {
            throw new ArgumentException(
                "Data abonamentului este invalidă.",
                nameof(subscription));
        }
    }

    private static void ValidateId(
        Guid value,
        string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul este invalid.",
                parameterName);
        }
    }

    private sealed class ConnectionState
    {
        public ConnectionState(
            ChatConnectionIdentity identity,
            Action abortConnection)
        {
            Identity = identity;

            AbortConnection = abortConnection;
        }

        public ChatConnectionIdentity Identity { get; }

        public Action AbortConnection { get; }

        public Dictionary<Guid, ChatConversationSubscription>
            Subscriptions
        { get; } = new();
    }
}