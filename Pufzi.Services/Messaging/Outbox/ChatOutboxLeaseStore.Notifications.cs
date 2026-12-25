using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Outbox;

public sealed partial class ChatOutboxLeaseStore
{
    public async Task<ChatOutboxLease?>
        TryClaimNextNotificationEventAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var candidateIds =
            await GetClaimableNotificationEvents(nowUtc)
                .AsNoTracking()
                .OrderBy(x => x.AvailableAt)
                .ThenBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(
                    ChatOutboxProcessingPolicy
                        .ClaimCandidateCount)
                .ToArrayAsync(cancellationToken);

        foreach (var candidateId in candidateIds)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            var lockId = Guid.NewGuid();

            var lockedUntil =
                nowUtc.Add(
                    ChatOutboxProcessingPolicy
                        .LeaseDuration);

            var affectedRows =
                await GetClaimableNotificationEvents(nowUtc)
                    .Where(x => x.Id == candidateId)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.LockId,
                                (Guid?)lockId)
                            .SetProperty(
                                x => x.LockedUntil,
                                (DateTime?)lockedUntil)
                            .SetProperty(
                                x => x.AttemptCount,
                                x => x.AttemptCount + 1),
                        cancellationToken);

            if (affectedRows != 1)
            {
                continue;
            }

            var readNowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            var claimedEvent =
                await _dbContext.ChatOutbox
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x =>
                            x.Id == candidateId &&
                            x.LockId == lockId &&
                            x.LockedUntil > readNowUtc &&
                            x.Type ==
                                ChatEventType.MessageCreated &&
                            x.SignalRProcessedAt != null &&
                            x.NotificationsProcessedAt == null &&
                            x.ProcessedAt == null &&
                            x.FailedAt == null,
                        cancellationToken);

            if (claimedEvent is null)
            {
                continue;
            }

            return new ChatOutboxLease
            {
                OutboxEvent = claimedEvent,

                LockId = lockId
            };
        }

        return null;
    }

    public async Task<int>
        MarkExhaustedNotificationEventsAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return await _dbContext.ChatOutbox
            .Where(x =>
                x.Type ==
                    ChatEventType.MessageCreated &&
                x.SignalRProcessedAt != null &&
                x.NotificationsProcessedAt == null &&
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.AttemptCount >=
                    ChatOutboxProcessingPolicy.MaxAttempts &&
                (
                    x.LockedUntil == null ||
                    x.LockedUntil <= nowUtc
                ))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.FailedAt,
                        (DateTime?)nowUtc)
                    .SetProperty(
                        x => x.LastError,
                        "Notifications: Processing lease expired " +
                        "after maximum attempts.")
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    public Task<bool> IsNotificationLeaseActiveAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return GetOwnedNotificationEvent(
                lease,
                nowUtc)
            .AnyAsync(cancellationToken);
    }

    public async Task<bool>
        TryMarkNotificationsProcessedAsync(
            ChatOutboxLease lease,
            CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Notification checkpoint requires " +
                "an active transaction.");
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var affectedRows =
            await GetOwnedNotificationEvent(
                    lease,
                    nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.NotificationsProcessedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.ProcessedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null)
                        .SetProperty(
                            x => x.LastError,
                            (string?)null),
                    cancellationToken);

        return affectedRows == 1;
    }

    public async Task<bool>
        TryFailNotificationAttemptAsync(
            ChatOutboxLease lease,
            Exception exception,
            CancellationToken cancellationToken = default)
    {
        ValidateLease(lease);

        ArgumentNullException.ThrowIfNull(exception);

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var attemptCount =
            lease.OutboxEvent.AttemptCount;

        var terminalFailure =
            attemptCount >=
                ChatOutboxProcessingPolicy.MaxAttempts;

        var availableAt = terminalFailure
            ? nowUtc
            : nowUtc.Add(
                ChatOutboxProcessingPolicy.GetRetryDelay(
                    attemptCount));

        DateTime? failedAt = terminalFailure
            ? nowUtc
            : null;

        var lastError =
            $"Notifications: {exception.GetType().Name}";

        if (lastError.Length > 128)
        {
            lastError = lastError[..128];
        }

        var affectedRows =
            await GetOwnedNotificationEvent(
                    lease,
                    nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.AvailableAt,
                            availableAt)
                        .SetProperty(
                            x => x.FailedAt,
                            failedAt)
                        .SetProperty(
                            x => x.LastError,
                            lastError)
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null),
                    cancellationToken);

        return affectedRows == 1;
    }

    private IQueryable<ChatOutbox>
        GetClaimableNotificationEvents(
            DateTime nowUtc)
    {
        return _dbContext.ChatOutbox
            .Where(x =>
                x.Type ==
                    ChatEventType.MessageCreated &&
                x.SignalRProcessedAt != null &&
                x.NotificationsProcessedAt == null &&
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.AvailableAt <= nowUtc &&
                x.AttemptCount <
                    ChatOutboxProcessingPolicy.MaxAttempts &&
                (
                    x.LockedUntil == null ||
                    x.LockedUntil <= nowUtc
                ));
    }

    private IQueryable<ChatOutbox>
        GetOwnedNotificationEvent(
            ChatOutboxLease lease,
            DateTime nowUtc)
    {
        ValidateLease(lease);

        return _dbContext.ChatOutbox
            .Where(x =>
                x.Id == lease.OutboxEvent.Id &&
                x.LockId == lease.LockId &&
                x.LockedUntil > nowUtc &&
                x.AttemptCount ==
                    lease.OutboxEvent.AttemptCount &&
                x.Type ==
                    ChatEventType.MessageCreated &&
                x.SignalRProcessedAt != null &&
                x.NotificationsProcessedAt == null &&
                x.ProcessedAt == null &&
                x.FailedAt == null);
    }
}