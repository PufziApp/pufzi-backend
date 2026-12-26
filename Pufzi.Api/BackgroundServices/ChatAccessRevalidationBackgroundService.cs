using Pufzi.Api.Hubs.Messaging;

namespace Pufzi.Api.BackgroundServices;

internal sealed class ChatAccessRevalidationBackgroundService
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly ILogger<
        ChatAccessRevalidationBackgroundService> _logger;

    public ChatAccessRevalidationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<
            ChatAccessRevalidationBackgroundService> logger)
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
                await RevalidateAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(
                stoppingToken));
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RevalidateAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var revocationService =
                scope.ServiceProvider
                    .GetRequiredService<
                        ChatAccessRevocationService>();

            await revocationService
                .RevalidateConnectionsAsync(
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
                "An error occurred while revalidating " +
                "chat connections.");
        }
    }
}