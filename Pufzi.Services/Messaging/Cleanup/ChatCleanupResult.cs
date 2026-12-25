namespace Pufzi.Services.Messaging.Cleanup;

public sealed class ChatCleanupResult
{
    public int ProcessedOutboxDeleted { get; init; }

    public int FailedOutboxDeleted { get; init; }

    public int RecoveredAttachments { get; init; }

    public int ExpiredAttachments { get; init; }

    public int AttachmentBlobsDeleted { get; init; }

    public int AttachmentBlobDeletionFailures { get; init; }

    public int AttachmentMetadataDeleted { get; init; }

    public int ExpiredWebPushDeliveries { get; init; }

    public int CompletedWebPushDeliveriesDeleted { get; init; }

    public int FailedWebPushDeliveriesDeleted { get; init; }

    public int WebPushSubscriptionsDeactivated { get; init; }

    public int WebPushSubscriptionsDeleted { get; init; }

    public int TotalAffected =>
        ProcessedOutboxDeleted +
        FailedOutboxDeleted +
        RecoveredAttachments +
        ExpiredAttachments +
        AttachmentBlobsDeleted +
        AttachmentMetadataDeleted +
        ExpiredWebPushDeliveries +
        CompletedWebPushDeliveriesDeleted +
        FailedWebPushDeliveriesDeleted +
        WebPushSubscriptionsDeactivated +
        WebPushSubscriptionsDeleted;
}