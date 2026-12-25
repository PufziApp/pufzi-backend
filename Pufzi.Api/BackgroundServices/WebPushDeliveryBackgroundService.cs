using Pufzi.Services.Notifications.WebPush;

namespace Pufzi.Api.BackgroundServices;

public sealed class WebPushDeliveryBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly ILogger<WebPushDeliveryBackgroundService>
        _logger;

    public WebPushDeliveryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<WebPushDeliveryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;

        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Web Push delivery background service started.");

        try
        {
            await ProcessDeliveriesAsync(stoppingToken);

            using var timer =
                new PeriodicTimer(CheckInterval);

            while (await timer.WaitForNextTickAsync(
                       stoppingToken))
            {
                await ProcessDeliveriesAsync(
                    stoppingToken);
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
                "Web Push delivery background service stopped.");
        }
    }

    private async Task ProcessDeliveriesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var processor =
                scope.ServiceProvider
                    .GetRequiredService<
                        IWebPushDeliveryProcessor>();

            var claimedCount =
                await processor.ProcessBatchAsync(
                    cancellationToken);

            if (claimedCount > 0)
            {
                _logger.LogDebug(
                    "Web Push batch completed. " +
                    "Claimed deliveries: {Count}.",
                    claimedCount);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Web Push background processing failed " +
                "with exception type {ExceptionType}.",
                exception.GetType().Name);
        }
    }
}