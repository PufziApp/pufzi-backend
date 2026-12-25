using Pufzi.Api.Hubs.Messaging;

namespace Pufzi.Api.BackgroundServices;

internal sealed class ChatTypingCleanupBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromSeconds(1);

    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly ILogger<
        ChatTypingCleanupBackgroundService> _logger;

    public ChatTypingCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<
            ChatTypingCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer =
            new PeriodicTimer(CheckInterval);

        try
        {
            do
            {
                await CleanupAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(
                stoppingToken));
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task CleanupAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var typingService =
                scope.ServiceProvider
                    .GetRequiredService<
                        ChatTypingService>();

            await typingService.CleanupExpiredAsync(
                cancellationToken);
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
                "An error occurred while cleaning up " +
                "expired typing states.");
        }
    }
}