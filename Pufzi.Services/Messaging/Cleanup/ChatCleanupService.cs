using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Pufzi.Data.Database;
using Pufzi.Infrastructure.Storage;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
    : IChatCleanupService
{
    private readonly PufziDbContext _dbContext;

    private readonly ChatCleanupOptions _options;

    private readonly TimeProvider _timeProvider;

    private readonly IPrivateBlobStorageService
        _privateBlobStorage;

    private readonly ILogger<ChatCleanupService>
        _logger;

    public ChatCleanupService(
        PufziDbContext dbContext,
        IOptions<ChatCleanupOptions> options,
        TimeProvider timeProvider,
        IPrivateBlobStorageService privateBlobStorage,
        ILogger<ChatCleanupService> logger)
    {
        _dbContext = dbContext;
        _options = options.Value;
        _timeProvider = timeProvider;
        _privateBlobStorage = privateBlobStorage;
        _logger = logger;
    }

    public async Task<ChatCleanupResult> CleanupAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return new ChatCleanupResult();
        }

        var outbox =
            await CleanupOutboxAsync(
                cancellationToken);

        var attachmentStates =
            await CleanupAttachmentStatesAsync(
                cancellationToken);

        var blobs =
            await CleanupDeletedAttachmentBlobsAsync(
                cancellationToken);

        var attachmentMetadata =
            await CleanupDeletedAttachmentMetadataAsync(
                cancellationToken);

        var webPushDeliveries =
            await CleanupWebPushDeliveriesAsync(
                cancellationToken);

        var webPushSubscriptions =
            await CleanupWebPushSubscriptionsAsync(
                cancellationToken);

        return new ChatCleanupResult
        {
            ProcessedOutboxDeleted =
                outbox.ProcessedDeleted,

            FailedOutboxDeleted =
                outbox.FailedDeleted,

            RecoveredAttachments =
                attachmentStates.Recovered,

            ExpiredAttachments =
                attachmentStates.ExpiredMarkedDeleted,

            AttachmentBlobsDeleted =
                blobs.BlobsMarkedDeleted,

            AttachmentBlobDeletionFailures =
                blobs.Failed,

            AttachmentMetadataDeleted =
                attachmentMetadata,

            ExpiredWebPushDeliveries =
                webPushDeliveries.ExpiredMarkedSkipped,

            CompletedWebPushDeliveriesDeleted =
                webPushDeliveries.CompletedDeleted,

            FailedWebPushDeliveriesDeleted =
                webPushDeliveries.FailedDeleted,

            WebPushSubscriptionsDeactivated =
                webPushSubscriptions.Deactivated,

            WebPushSubscriptionsDeleted =
                webPushSubscriptions.Deleted
        };
    }

    private async Task<int> ExecuteBatchesAsync(
        Func<CancellationToken, Task<int>> executeBatch,
        CancellationToken cancellationToken)
    {
        var totalAffected = 0;

        for (var batch = 0;
             batch < _options.MaxBatchesPerRun;
             batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var affectedRows =
                await executeBatch(cancellationToken);

            totalAffected += affectedRows;

            if (affectedRows < _options.BatchSize)
            {
                break;
            }
        }

        return totalAffected;
    }
}