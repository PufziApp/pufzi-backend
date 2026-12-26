namespace Pufzi.Services.Messaging.Outbox;

public interface IChatOutboxLeaseStore
{
    Task<ChatOutboxLease?>
        TryClaimNextSignalREventAsync(
            CancellationToken cancellationToken = default);

    Task<int> MarkExhaustedSignalREventsAsync(
        CancellationToken cancellationToken = default);

    Task<bool> IsSignalRLeaseActiveAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default);

    Task<bool> TryRenewSignalRLeaseAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarkSignalRProcessedAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default);

    Task<bool> TryFailSignalRAttemptAsync(
        ChatOutboxLease lease,
        Exception exception,
        CancellationToken cancellationToken = default);

    Task<ChatOutboxLease?> TryClaimNextNotificationEventAsync(
        CancellationToken cancellationToken = default);

    Task<int> MarkExhaustedNotificationEventsAsync(
        CancellationToken cancellationToken = default);

    Task<bool> IsNotificationLeaseActiveAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarkNotificationsProcessedAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken = default);

    Task<bool> TryFailNotificationAttemptAsync(
        ChatOutboxLease lease,
        Exception exception,
        CancellationToken cancellationToken = default);
}