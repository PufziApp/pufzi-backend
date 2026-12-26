using Microsoft.Extensions.Options;
using Pufzi.Services.Messaging.Cleanup;

namespace Pufzi.Api.BackgroundServices;

public sealed class ChatCleanupBackgroundService
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ChatCleanupOptions _options;

    private readonly ILogger<ChatCleanupBackgroundService>
        _logger;

    public ChatCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<ChatCleanupOptions> options,
        ILogger<ChatCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation(
                "Messaging cleanup is disabled.");

            return;
        }

        var cleanupInterval =
            TimeSpan.FromMinutes(
                _options.IntervalMinutes);

        var errorDelay =
            TimeSpan.FromSeconds(
                _options.ErrorRetryDelaySeconds);

        _logger.LogInformation(
            "Messaging cleanup background service started. " +
            "IntervalMinutes: {IntervalMinutes}, " +
            "BatchSize: {BatchSize}.",
            _options.IntervalMinutes,
            _options.BatchSize);

        while (!stoppingToken.IsCancellationRequested)
        {
            var nextDelay = cleanupInterval;

            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var cleanupService =
                    scope.ServiceProvider
                        .GetRequiredService<IChatCleanupService>();

                var result =
                    await cleanupService.CleanupAsync(
                        stoppingToken);

                _logger.LogInformation(
                    "Messaging cleanup completed. " +
                    "ProcessedOutbox: {ProcessedOutbox}, " +
                    "FailedOutbox: {FailedOutbox}, " +
                    "RecoveredAttachments: {RecoveredAttachments}, " +
                    "ExpiredAttachments: {ExpiredAttachments}, " +
                    "DeletedBlobs: {DeletedBlobs}, " +
                    "BlobFailures: {BlobFailures}, " +
                    "DeletedMetadata: {DeletedMetadata}, " +
                    "ExpiredWebPush: {ExpiredWebPush}, " +
                    "CompletedWebPush: {CompletedWebPush}, " +
                    "FailedWebPush: {FailedWebPush}, " +
                    "DeactivatedSubscriptions: {DeactivatedSubscriptions}, " +
                    "DeletedSubscriptions: {DeletedSubscriptions}, " +
                    "TotalAffected: {TotalAffected}.",

                    result.ProcessedOutboxDeleted,
                    result.FailedOutboxDeleted,
                    result.RecoveredAttachments,
                    result.ExpiredAttachments,
                    result.AttachmentBlobsDeleted,
                    result.AttachmentBlobDeletionFailures,
                    result.AttachmentMetadataDeleted,
                    result.ExpiredWebPushDeliveries,
                    result.CompletedWebPushDeliveriesDeleted,
                    result.FailedWebPushDeliveriesDeleted,
                    result.WebPushSubscriptionsDeactivated,
                    result.WebPushSubscriptionsDeleted,
                    result.TotalAffected);

                if (result.AttachmentBlobDeletionFailures > 0)
                {
                    nextDelay = errorDelay;
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    "Messaging cleanup failed with " +
                    "exception type {ExceptionType}.",
                    exception.GetType().Name);

                nextDelay = errorDelay;
            }

            try
            {
                await Task.Delay(
                    nextDelay,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "Messaging cleanup background service stopped.");
    }
}