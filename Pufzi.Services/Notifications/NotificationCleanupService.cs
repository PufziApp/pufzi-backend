using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Elimină înregistrările tehnice finalizate
/// care au depășit perioada de retenție.
/// </summary>
public sealed class NotificationCleanupService : INotificationCleanupService
{
    private const int BatchSize = 1000;

    private const int MaxBatches = 20;

    private static readonly TimeSpan SuccessRetention =
        TimeSpan.FromDays(7);

    private static readonly TimeSpan FailureRetention =
        TimeSpan.FromDays(30);

    private readonly PufziDbContext _dbContext;

    private readonly ILogger<NotificationCleanupService>
        _logger;

    public NotificationCleanupService(
        PufziDbContext dbContext,
        ILogger<NotificationCleanupService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<int> CleanupAsync(
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;

        var successCutoff =
            nowUtc.Subtract(SuccessRetention);

        var failureCutoff =
            nowUtc.Subtract(FailureRetention);

        var processedOutboxCount =
            await DeleteOutboxAsync(
                _dbContext.NotificationOutbox
                    .Where(x =>
                        x.ProcessedAt != null &&
                        x.ProcessedAt <= successCutoff &&
                        x.FailedAt == null &&
                        x.LockId == null &&
                        x.LockedUntil == null)
                    .OrderBy(x => x.ProcessedAt)
                    .ThenBy(x => x.Id),
                cancellationToken);

        var failedOutboxCount =
            await DeleteOutboxAsync(
                _dbContext.NotificationOutbox
                    .Where(x =>
                        x.FailedAt != null &&
                        x.FailedAt <= failureCutoff &&
                        x.ProcessedAt == null &&
                        x.LockId == null &&
                        x.LockedUntil == null)
                    .OrderBy(x => x.FailedAt)
                    .ThenBy(x => x.Id),
                cancellationToken);

        var sentDeliveryCount =
            await DeleteDeliveriesAsync(
                NotificationDeliveryStatus.Sent,
                successCutoff,
                cancellationToken);

        var skippedDeliveryCount =
            await DeleteDeliveriesAsync(
                NotificationDeliveryStatus.Skipped,
                successCutoff,
                cancellationToken);

        var failedDeliveryCount =
            await DeleteDeliveriesAsync(
                NotificationDeliveryStatus.Failed,
                failureCutoff,
                cancellationToken);

        var totalCount =
            processedOutboxCount +
            failedOutboxCount +
            sentDeliveryCount +
            skippedDeliveryCount +
            failedDeliveryCount;

        _logger.LogInformation(
            "Notification cleanup completed. " +
            "ProcessedOutbox: {ProcessedOutbox}, " +
            "FailedOutbox: {FailedOutbox}, " +
            "SentDeliveries: {SentDeliveries}, " +
            "SkippedDeliveries: {SkippedDeliveries}, " +
            "FailedDeliveries: {FailedDeliveries}, " +
            "Total: {Total}.",
            processedOutboxCount,
            failedOutboxCount,
            sentDeliveryCount,
            skippedDeliveryCount,
            failedDeliveryCount,
            totalCount);

        return totalCount;
    }

    private async Task<int> DeleteOutboxAsync(
        IQueryable<NotificationOutbox> query,
        CancellationToken cancellationToken)
    {
        var totalDeleted = 0;

        for (var batch = 0; batch < MaxBatches; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchIds = query
                .Select(x => x.Id)
                .Take(BatchSize);

            var deletedCount =
                await _dbContext.NotificationOutbox
                    .Where(x => batchIds.Contains(x.Id))
                    .ExecuteDeleteAsync(
                        cancellationToken);

            totalDeleted += deletedCount;

            if (deletedCount < BatchSize)
            {
                break;
            }
        }

        return totalDeleted;
    }

    private async Task<int> DeleteDeliveriesAsync(
        NotificationDeliveryStatus status,
        DateTime cutoffUtc,
        CancellationToken cancellationToken)
    {
        var totalDeleted = 0;

        var query =
            _dbContext.NotificationDeliveries
                .Where(x =>
                    x.Status == status &&
                    x.CompletedAt != null &&
                    x.CompletedAt <= cutoffUtc &&
                    x.LockId == null &&
                    x.LockedUntil == null &&
                    !_dbContext.NotificationOutbox.Any(o =>
                        o.NotificationId == x.NotificationId &&
                        o.ProcessedAt == null &&
                        o.FailedAt == null));

        for (var batch = 0; batch < MaxBatches; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchIds = query
                .OrderBy(x => x.CompletedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(BatchSize);

            var deletedCount =
                await _dbContext.NotificationDeliveries
                    .Where(x => batchIds.Contains(x.Id))
                    .ExecuteDeleteAsync(
                        cancellationToken);

            totalDeleted += deletedCount;

            if (deletedCount < BatchSize)
            {
                break;
            }
        }

        return totalDeleted;
    }
}