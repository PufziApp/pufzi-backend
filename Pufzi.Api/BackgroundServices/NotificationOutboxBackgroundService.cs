using Pufzi.Services.Notifications;

namespace Pufzi.Api.BackgroundServices;

/// <summary>
/// Procesează periodic notificările disponibile
/// în Transactional Outbox.
/// </summary>
public sealed class NotificationOutboxBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<
        NotificationOutboxBackgroundService> _logger;

    public NotificationOutboxBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationOutboxBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Notification outbox background service started.");

        try
        {
            await ProcessOutboxAsync(stoppingToken);

            using var timer =
                new PeriodicTimer(CheckInterval);

            while (await timer.WaitForNextTickAsync(
                       stoppingToken))
            {
                await ProcessOutboxAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Oprirea normală a aplicației.
        }
        finally
        {
            _logger.LogInformation(
                "Notification outbox background service stopped.");
        }
    }

    private async Task ProcessOutboxAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var processor =
                scope.ServiceProvider
                    .GetRequiredService<
                        INotificationOutboxProcessor>();

            var processedCount =
                await processor.ProcessBatchAsync(
                    cancellationToken);

            if (processedCount > 0)
            {
                _logger.LogInformation(
                    "Notification outbox batch completed. " +
                    "Claimed messages: {Count}.",
                    processedCount);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "An error occurred while processing " +
                "the notification outbox.");
        }
    }
}