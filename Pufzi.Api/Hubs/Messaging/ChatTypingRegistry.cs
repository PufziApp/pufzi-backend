namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatTypingRegistry
{
    private static readonly TimeSpan TypingDuration =
        TimeSpan.FromSeconds(6);

    private static readonly TimeSpan RefreshInterval =
        TimeSpan.FromSeconds(2);

    private readonly object _syncRoot = new();

    private readonly TimeProvider _timeProvider;

    private readonly Dictionary<
        (string ConnectionId, Guid ConversationId),
        ChatTypingState> _states = new();

    private long _revision;

    public ChatTypingRegistry(
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
    }

    public IReadOnlyList<ChatTypingChange> StartOrRefresh(
        ChatConnectionIdentity identity,
        ChatConversationSubscription subscription)
    {
        ArgumentNullException.ThrowIfNull(identity);

        ArgumentNullException.ThrowIfNull(subscription);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            identity.ConnectionId);

        ValidateSubscription(subscription);

        var key = (
            identity.ConnectionId,
            subscription.ConversationId);

        lock (_syncRoot)
        {
            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            _states.TryGetValue(
                key,
                out var previousState);

            if (previousState is not null &&
                ReferenceEquals(
                    previousState.Subscription,
                    subscription) &&
                previousState.ExpiresAt > nowUtc &&
                nowUtc - previousState.RefreshedAt <
                    RefreshInterval)
            {
                return Array.Empty<ChatTypingChange>();
            }

            var currentState =
                new ChatTypingState
                {
                    Identity = identity,

                    Subscription = subscription,

                    RefreshedAt = nowUtc,

                    ExpiresAt = nowUtc.Add(
                        TypingDuration)
                };

            var changes =
                new List<ChatTypingChange>();

            if (previousState is not null &&
                GetParticipantKey(previousState) !=
                    GetParticipantKey(currentState))
            {
                _states.Remove(key);

                changes.Add(
                    CreateChange(
                        previousState,
                        nowUtc));
            }

            _states[key] = currentState;

            changes.Add(
                CreateChange(
                    currentState,
                    nowUtc));

            return changes;
        }
    }

    public ChatTypingChange? Stop(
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
            if (!_states.Remove(
                    (connectionId, conversationId),
                    out var state))
            {
                return null;
            }

            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            return CreateChange(
                state,
                nowUtc);
        }
    }

    public IReadOnlyList<ChatTypingChange>
        RemoveConnection(
            string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionId);

        lock (_syncRoot)
        {
            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            return RemoveMatchingStates(
                state =>
                    state.Identity.ConnectionId ==
                        connectionId,
                nowUtc);
        }
    }

    public IReadOnlyList<ChatTypingChange>
        RemoveExpired()
    {
        lock (_syncRoot)
        {
            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            return RemoveMatchingStates(
                state =>
                    state.ExpiresAt <= nowUtc,
                nowUtc);
        }
    }

    public bool IsCurrent(
        ChatTypingState expectedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);

        var key = (
            expectedState.Identity.ConnectionId,
            expectedState.Subscription.ConversationId);

        lock (_syncRoot)
        {
            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            return _states.TryGetValue(
                       key,
                       out var currentState) &&
                   ReferenceEquals(
                       currentState,
                       expectedState) &&
                   currentState.ExpiresAt > nowUtc;
        }
    }

    private IReadOnlyList<ChatTypingChange>
        RemoveMatchingStates(
            Func<ChatTypingState, bool> predicate,
            DateTime nowUtc)
    {
        var matchingStates =
            _states
                .Where(x => predicate(x.Value))
                .ToArray();

        foreach (var item in matchingStates)
        {
            _states.Remove(item.Key);
        }

        return matchingStates
            .Select(x => x.Value)
            .GroupBy(GetParticipantKey)
            .Select(group =>
                CreateChange(
                    group.First(),
                    nowUtc))
            .ToArray();
    }

    private ChatTypingChange CreateChange(
        ChatTypingState originState,
        DateTime nowUtc)
    {
        var participantKey =
            GetParticipantKey(originState);

        var activeConnections =
            _states.Values
                .Where(x =>
                    GetParticipantKey(x) ==
                        participantKey &&
                    x.ExpiresAt > nowUtc)
                .ToArray();

        return new ChatTypingChange
        {
            ConversationId =
                participantKey.ConversationId,

            ParticipantId =
                participantKey.ParticipantId,

            ParticipantJoinedAt =
                participantKey.ParticipantJoinedAt,

            Revision = checked(++_revision),

            OriginIdentity =
                originState.Identity,

            ActiveConnections =
                Array.AsReadOnly(activeConnections)
        };
    }

    private static (
        Guid ConversationId,
        Guid ParticipantId,
        DateTime ParticipantJoinedAt)
        GetParticipantKey(
            ChatTypingState state)
    {
        return (
            state.Subscription.ConversationId,
            state.Subscription.ParticipantId,
            state.Subscription.ParticipantJoinedAt);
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

        if (subscription.ParticipantJoinedAt.Kind !=
            DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Data participării trebuie să fie UTC.",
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
}