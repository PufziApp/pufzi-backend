using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    public async Task<(
        int ExpiredMarkedSkipped,
        int CompletedDeleted,
        int FailedDeleted)> CleanupWebPushDeliveriesAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var notificationCutoff =
            nowUtc.AddHours(
                -NotificationExpirationPolicy.DefaultLifetimeHours);

        var completedCutoff =
            nowUtc.AddDays(
                -_options.CompletedWebPushDeliveryRetentionDays);

        var failedCutoff =
            nowUtc.AddDays(
                -_options.FailedWebPushDeliveryRetentionDays);

        var expiredMarkedSkipped =
            await ExpirePendingWebPushDeliveriesAsync(
                nowUtc,
                notificationCutoff,
                cancellationToken);

        var completedDeleted =
            await DeleteWebPushDeliveriesAsync(
                completedCutoff,
                notificationCutoff,
                failed: false,
                cancellationToken);

        var failedDeleted =
            await DeleteWebPushDeliveriesAsync(
                failedCutoff,
                notificationCutoff,
                failed: true,
                cancellationToken);

        return (
            expiredMarkedSkipped,
            completedDeleted,
            failedDeleted);
    }

    private async Task<int> ExpirePendingWebPushDeliveriesAsync(
        DateTime nowUtc,
        DateTime notificationCutoff,
        CancellationToken cancellationToken)
    {
        var query =
            _dbContext.WebPushDeliveries
                .Where(x =>
                    x.Status ==
                        NotificationDeliveryStatus.Pending &&

                    x.CompletedAt == null &&

                    x.Notification.Type ==
                        NotificationType.ChatMessageReceived &&

                    x.Notification.CreatedAt <=
                        notificationCutoff &&

                    (
                        x.LockedUntil == null ||
                        x.LockedUntil <= nowUtc
                    ));

        var batchIds =
            query
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        return await ExecuteBatchesAsync(
            token => query
                .Where(x => batchIds.Contains(x.Id))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            NotificationDeliveryStatus.Skipped)
                        .SetProperty(
                            x => x.CompletedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.LastError,
                            "NotificationExpired")
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null),
                    token),
            cancellationToken);
    }

    private async Task<int> DeleteWebPushDeliveriesAsync(
        DateTime cutoff,
        DateTime notificationCutoff,
        bool failed,
        CancellationToken cancellationToken)
    {
        var query =
            _dbContext.WebPushDeliveries
                .Where(x =>
                    (
                        failed
                            ? x.Status ==
                                NotificationDeliveryStatus.Failed
                            : (
                                x.Status ==
                                    NotificationDeliveryStatus.Sent ||
                                x.Status ==
                                    NotificationDeliveryStatus.Skipped
                            )
                    ) &&

                    x.CompletedAt != null &&
                    x.CompletedAt <= cutoff &&

                    x.LockId == null &&
                    x.LockedUntil == null &&

                    x.Notification.CreatedAt <=
                        notificationCutoff &&

                    !_dbContext.NotificationOutbox.Any(o =>
                        o.NotificationId == x.NotificationId &&
                        o.ProcessedAt == null &&
                        o.FailedAt == null));

        var batchIds =
            query
                .OrderBy(x => x.CompletedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        return await ExecuteBatchesAsync(
            token => query
                .Where(x => batchIds.Contains(x.Id))
                .ExecuteDeleteAsync(token),
            cancellationToken);
    }
}