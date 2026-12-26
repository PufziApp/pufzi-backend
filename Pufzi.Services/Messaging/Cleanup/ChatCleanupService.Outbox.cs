using Microsoft.EntityFrameworkCore;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    public async Task<(
        int ProcessedDeleted,
        int FailedDeleted)> CleanupOutboxAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var processedCutoff =
            nowUtc.AddDays(
                -_options.ProcessedOutboxRetentionDays);

        var failedCutoff =
            nowUtc.AddDays(
                -_options.FailedOutboxRetentionDays);

        var processedQuery =
            _dbContext.ChatOutbox.Where(x =>
                x.ProcessedAt != null &&
                x.ProcessedAt <= processedCutoff &&
                x.SignalRProcessedAt != null &&
                x.NotificationsProcessedAt != null &&
                x.FailedAt == null &&
                x.LockId == null &&
                x.LockedUntil == null);

        var processedBatchIds =
            processedQuery
                .OrderBy(x => x.ProcessedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        var processedDeleted =
            await ExecuteBatchesAsync(
                token => processedQuery
                    .Where(x =>
                        processedBatchIds.Contains(x.Id))
                    .ExecuteDeleteAsync(token),
                cancellationToken);

        var failedQuery =
            _dbContext.ChatOutbox.Where(x =>
                x.FailedAt != null &&
                x.FailedAt <= failedCutoff &&
                x.ProcessedAt == null &&
                x.LockId == null &&
                x.LockedUntil == null);

        var failedBatchIds =
            failedQuery
                .OrderBy(x => x.FailedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        var failedDeleted =
            await ExecuteBatchesAsync(
                token => failedQuery
                    .Where(x =>
                        failedBatchIds.Contains(x.Id))
                    .ExecuteDeleteAsync(token),
                cancellationToken);

        return (
            processedDeleted,
            failedDeleted);
    }
}