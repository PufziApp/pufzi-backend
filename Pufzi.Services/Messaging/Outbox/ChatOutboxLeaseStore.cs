using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Outbox;

public sealed partial class ChatOutboxLeaseStore
    : IChatOutboxLeaseStore
{
    private readonly PufziDbContext
        _dbContext;

    private readonly TimeProvider
        _timeProvider;

    public ChatOutboxLeaseStore(
        PufziDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<ChatOutboxLease?>
        TryClaimNextSignalREventAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var candidateIds =
            await GetClaimableSignalREvents(nowUtc)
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
                await GetClaimableSignalREvents(nowUtc)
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
                            x.SignalRProcessedAt == null &&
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
        MarkExhaustedSignalREventsAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return await _dbContext.ChatOutbox
            .Where(x =>
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.SignalRProcessedAt == null &&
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
                        "Processing lease expired after maximum attempts.")
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    public Task<bool> IsSignalRLeaseActiveAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return GetOwnedSignalREvent(
                lease,
                nowUtc)
            .AnyAsync(cancellationToken);
    }

    public async Task<bool> TryRenewSignalRLeaseAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var lockedUntil =
            nowUtc.Add(
                ChatOutboxProcessingPolicy.LeaseDuration);

        var affectedRows =
            await GetOwnedSignalREvent(
                    lease,
                    nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.LockedUntil,
                            x => x.LockedUntil > lockedUntil
                                ? x.LockedUntil
                                : (DateTime?)lockedUntil),
                    cancellationToken);

        return affectedRows == 1;
    }

    public async Task<bool> TryMarkSignalRProcessedAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var affectedRows =
            await GetOwnedSignalREvent(
                    lease,
                    nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.SignalRProcessedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.NotificationsProcessedAt,
                            x => x.Type ==
                                     ChatEventType.MessageCreated
                                ? x.NotificationsProcessedAt
                                : x.NotificationsProcessedAt ??
                                    nowUtc)
                        .SetProperty(
                            x => x.ProcessedAt,
                            x => x.Type !=
                                     ChatEventType.MessageCreated ||
                                 x.NotificationsProcessedAt != null
                                ? (DateTime?)nowUtc
                                : null)
                        .SetProperty(
                            x => x.AttemptCount,
                            x => x.Type ==
                                     ChatEventType.MessageCreated &&
                                 x.NotificationsProcessedAt == null
                                ? 0
                                : x.AttemptCount)
                        .SetProperty(
                            x => x.AvailableAt,
                            nowUtc)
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

    public async Task<bool> TryFailSignalRAttemptAsync(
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
            $"SignalR: {exception.GetType().Name}";

        if (lastError.Length > 128)
        {
            lastError = lastError[..128];
        }

        var affectedRows =
            await GetOwnedSignalREvent(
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
        GetClaimableSignalREvents(
            DateTime nowUtc)
    {
        return _dbContext.ChatOutbox
            .Where(x =>
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.SignalRProcessedAt == null &&
                x.AvailableAt <= nowUtc &&
                x.AttemptCount <
                    ChatOutboxProcessingPolicy.MaxAttempts &&
                (
                    x.LockedUntil == null ||
                    x.LockedUntil <= nowUtc
                ));
    }

    private IQueryable<ChatOutbox> GetOwnedSignalREvent(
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
                x.ProcessedAt == null &&
                x.FailedAt == null &&
                x.SignalRProcessedAt == null);
    }

    private static void ValidateLease(
        ChatOutboxLease lease)
    {
        ArgumentNullException.ThrowIfNull(lease);

        ArgumentNullException.ThrowIfNull(
            lease.OutboxEvent);

        if (lease.LockId == Guid.Empty ||
            lease.OutboxEvent.Id == Guid.Empty ||
            lease.OutboxEvent.LockId != lease.LockId ||
            lease.OutboxEvent.AttemptCount < 1 ||
            lease.OutboxEvent.AttemptCount >
                ChatOutboxProcessingPolicy.MaxAttempts)
        {
            throw new ArgumentException(
                "Datele lease-ului sunt invalide.",
                nameof(lease));
        }
    }
}