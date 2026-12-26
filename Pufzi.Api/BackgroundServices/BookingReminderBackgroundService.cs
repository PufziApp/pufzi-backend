using Pufzi.Services.Bookings.Reminders;

namespace Pufzi.Api.BackgroundServices;

public sealed class BookingReminderBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<BookingReminderBackgroundService>
        _logger;

    public BookingReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Booking reminder background service started.");

        try
        {
            await ProcessRemindersAsync(stoppingToken);

            using var timer =
                new PeriodicTimer(CheckInterval);

            while (await timer.WaitForNextTickAsync(
                       stoppingToken))
            {
                await ProcessRemindersAsync(
                    stoppingToken);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            _logger.LogInformation(
                "Booking reminder background service stopped.");
        }
    }

    private async Task ProcessRemindersAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var reminderService =
                scope.ServiceProvider
                    .GetRequiredService<IBookingReminderService>();

            var processedCount =
                await reminderService.ProcessRemindersAsync(
                    cancellationToken);

            if (processedCount > 0)
            {
                _logger.LogInformation(
                    "Booking reminders published: {Count}.",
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
                "An error occurred while processing booking reminders.");
        }
    }
}