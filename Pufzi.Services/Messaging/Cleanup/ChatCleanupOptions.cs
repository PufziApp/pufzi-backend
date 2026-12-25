namespace Pufzi.Services.Messaging.Cleanup;

public sealed class ChatCleanupOptions
{
    public const string SectionName =
        "Messaging:Cleanup";

    public bool Enabled { get; init; } = true;

    public int IntervalMinutes { get; init; } = 5;

    public int ErrorRetryDelaySeconds { get; init; } = 60;

    public int BatchSize { get; init; } = 100;

    public int MaxBatchesPerRun { get; init; } = 5;

    public int ProcessedOutboxRetentionDays { get; init; } = 7;

    public int FailedOutboxRetentionDays { get; init; } = 30;

    public int PendingValidationTimeoutMinutes { get; init; } = 30;

    public int BlobDeletionGraceMinutes { get; init; } = 15;

    public int DeletedUnattachedAttachmentRetentionDays
    {
        get;
        init;
    } = 30;

    public int CompletedWebPushDeliveryRetentionDays
    {
        get;
        init;
    } = 30;

    public int FailedWebPushDeliveryRetentionDays
    {
        get;
        init;
    } = 90;

    public int InactiveWebPushSubscriptionRetentionDays
    {
        get;
        init;
    } = 30;

    public bool IsValid()
    {
        return
            IntervalMinutes is >= 1 and <= 1440 &&

            ErrorRetryDelaySeconds is >= 10 and <= 3600 &&

            BatchSize is >= 1 and <= 1000 &&

            MaxBatchesPerRun is >= 1 and <= 20 &&

            ProcessedOutboxRetentionDays is >= 1 and <= 365 &&

            FailedOutboxRetentionDays >=
                ProcessedOutboxRetentionDays &&

            FailedOutboxRetentionDays <= 3650 &&

            PendingValidationTimeoutMinutes
                is >= 15 and <= 1440 &&

            BlobDeletionGraceMinutes
                is >= 5 and <= 1440 &&

            DeletedUnattachedAttachmentRetentionDays
                is >= 7 and <= 3650 &&

            CompletedWebPushDeliveryRetentionDays
                is >= 7 and <= 3650 &&

            FailedWebPushDeliveryRetentionDays >=
                CompletedWebPushDeliveryRetentionDays &&

            FailedWebPushDeliveryRetentionDays <= 3650 &&

            InactiveWebPushSubscriptionRetentionDays
                is >= 7 and <= 3650;
    }
}