using Pufzi.Services.Notifications;

namespace Pufzi.Api.BackgroundServices;

/// <summary>
/// Procesează periodic livrările individuale
/// ale notificărilor push.
/// </summary>
public sealed class NotificationDeliveryBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan IdleDelay =
        TimeSpan.FromSeconds(5);

    private static readonly TimeSpan ErrorDelay =
        TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<
        NotificationDeliveryBackgroundService> _logger;

    public NotificationDeliveryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationDeliveryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Notification delivery background service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int processedCount;

                await using (
                    var scope =
                        _scopeFactory.CreateAsyncScope())
                {
                    var processor =
                        scope.ServiceProvider
                            .GetRequiredService<
                                INotificationDeliveryProcessor>();

                    processedCount =
                        await processor.ProcessBatchAsync(
                            stoppingToken);
                }

                if (processedCount == 0)
                {
                    await Task.Delay(
                        IdleDelay,
                        stoppingToken);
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
                    "Notification delivery processing " +
                    "failed with exception type {ExceptionType}.",
                    exception.GetType().Name);

                try
                {
                    await Task.Delay(
                        ErrorDelay,
                        stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        _logger.LogInformation(
            "Notification delivery background service stopped.");
    }
}