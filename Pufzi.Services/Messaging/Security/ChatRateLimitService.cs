namespace Pufzi.Services.Messaging.Security;

public sealed class ChatRateLimitService
    : IChatRateLimitService
{
    private const int MaximumBuckets = 20_000;

    private static readonly TimeSpan CleanupInterval =
        TimeSpan.FromSeconds(30);

    private readonly object _sync = new();

    private readonly TimeProvider _timeProvider;

    private readonly Dictionary<BucketKey, Queue<long>>
        _buckets = new();

    private long _lastCleanupTimestamp;

    public ChatRateLimitService(
        TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;

        _lastCleanupTimestamp =
            _timeProvider.GetTimestamp();
    }

    public ChatRateLimitDecision TryAcquireMessageSend(
        Guid userId,
        Guid conversationId)
    {
        ValidateUserId(userId);

        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid conversation identifier.");
        }

        return Acquire(
            new BucketKey(
                LimitKind.MessageSendUser,
                userId,
                Guid.Empty),

            new BucketKey(
                LimitKind.MessageSendConversation,
                userId,
                conversationId));
    }

    public ChatRateLimitDecision TryAcquireHubInvocation(
        Guid userId,
        ChatHubRateLimitOperation operation)
    {
        ValidateUserId(userId);

        var globalKey = new BucketKey(
            LimitKind.HubInvocationUser,
            userId,
            Guid.Empty);

        return operation switch
        {
            ChatHubRateLimitOperation.JoinLeave =>
                Acquire(
                    globalKey,
                    new BucketKey(
                        LimitKind.HubJoinLeaveUser,
                        userId,
                        Guid.Empty)),

            ChatHubRateLimitOperation.Typing =>
                Acquire(
                    globalKey,
                    new BucketKey(
                        LimitKind.HubTypingUser,
                        userId,
                        Guid.Empty)),

            ChatHubRateLimitOperation.Other =>
                Acquire(globalKey),

            _ => throw new ArgumentOutOfRangeException(
                nameof(operation))
        };
    }

    private ChatRateLimitDecision Acquire(
        params BucketKey[] keys)
    {
        lock (_sync)
        {
            var now =
                _timeProvider.GetTimestamp();

            if (_timeProvider.GetElapsedTime(
                    _lastCleanupTimestamp,
                    now) >= CleanupInterval)
            {
                Cleanup(now);

                _lastCleanupTimestamp = now;
            }

            var retryAfter = TimeSpan.Zero;

            var missingBuckets = 0;

            foreach (var key in keys)
            {
                var limit = GetLimit(key.Kind);

                if (!_buckets.TryGetValue(
                        key,
                        out var timestamps))
                {
                    missingBuckets++;

                    continue;
                }

                RemoveExpired(
                    timestamps,
                    limit.Window,
                    now);

                if (timestamps.Count >= limit.PermitLimit)
                {
                    var oldestTimestamp =
                        timestamps.Peek();

                    var elapsed =
                        _timeProvider.GetElapsedTime(
                            oldestTimestamp,
                            now);

                    var remaining =
                        limit.Window - elapsed;

                    if (remaining > retryAfter)
                    {
                        retryAfter = remaining;
                    }
                }
            }

            if (retryAfter > TimeSpan.Zero)
            {
                return new ChatRateLimitDecision(
                    false,
                    retryAfter);
            }

            if (_buckets.Count + missingBuckets >
                MaximumBuckets)
            {
                return new ChatRateLimitDecision(
                    false,
                    CleanupInterval);
            }

            foreach (var key in keys)
            {
                if (!_buckets.TryGetValue(
                        key,
                        out var timestamps))
                {
                    timestamps = new Queue<long>();

                    _buckets.Add(
                        key,
                        timestamps);
                }

                timestamps.Enqueue(now);
            }

            return new ChatRateLimitDecision(
                true,
                TimeSpan.Zero);
        }
    }

    private void Cleanup(long now)
    {
        var emptyKeys =
            new List<BucketKey>();

        foreach (var entry in _buckets)
        {
            var limit =
                GetLimit(entry.Key.Kind);

            RemoveExpired(
                entry.Value,
                limit.Window,
                now);

            if (entry.Value.Count == 0)
            {
                emptyKeys.Add(entry.Key);
            }
        }

        foreach (var key in emptyKeys)
        {
            _buckets.Remove(key);
        }
    }

    private void RemoveExpired(
        Queue<long> timestamps,
        TimeSpan window,
        long now)
    {
        while (timestamps.TryPeek(
                   out var oldestTimestamp))
        {
            var elapsed =
                _timeProvider.GetElapsedTime(
                    oldestTimestamp,
                    now);

            if (elapsed < window)
            {
                break;
            }

            timestamps.Dequeue();
        }
    }

    private static Limit GetLimit(
        LimitKind kind)
    {
        return kind switch
        {
            LimitKind.MessageSendUser =>
                new Limit(
                    60,
                    TimeSpan.FromMinutes(1)),

            LimitKind.MessageSendConversation =>
                new Limit(
                    15,
                    TimeSpan.FromSeconds(10)),

            LimitKind.HubInvocationUser =>
                new Limit(
                    120,
                    TimeSpan.FromMinutes(1)),

            LimitKind.HubJoinLeaveUser =>
                new Limit(
                    30,
                    TimeSpan.FromMinutes(1)),

            LimitKind.HubTypingUser =>
                new Limit(
                    60,
                    TimeSpan.FromMinutes(1)),

            _ => throw new ArgumentOutOfRangeException(
                nameof(kind))
        };
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid user identifier.");
        }
    }

    private enum LimitKind
    {
        MessageSendUser,

        MessageSendConversation,

        HubInvocationUser,

        HubJoinLeaveUser,

        HubTypingUser
    }

    private readonly record struct BucketKey(
        LimitKind Kind,
        Guid UserId,
        Guid ConversationId);

    private readonly record struct Limit(
        int PermitLimit,
        TimeSpan Window);
}