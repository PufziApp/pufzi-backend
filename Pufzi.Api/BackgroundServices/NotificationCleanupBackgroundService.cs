using Pufzi.Services.Notifications;

namespace Pufzi.Api.BackgroundServices;

/// <summary>
/// Execută periodic curățarea înregistrărilor
/// tehnice vechi din modulul de notificări.
/// </summary>
public sealed class NotificationCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan CleanupInterval =
        TimeSpan.FromHours(24);

    private static readonly TimeSpan ErrorDelay =
        TimeSpan.FromMinutes(15);

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<
        NotificationCleanupBackgroundService> _logger;

    public NotificationCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Notification cleanup background service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var nextDelay = CleanupInterval;

            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var cleanupService =
                    scope.ServiceProvider
                        .GetRequiredService<
                            INotificationCleanupService>();

                await cleanupService.CleanupAsync(
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    "Notification cleanup failed " +
                    "with exception type {ExceptionType}.",
                    exception.GetType().Name);

                nextDelay = ErrorDelay;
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
            "Notification cleanup background service stopped.");
    }
}