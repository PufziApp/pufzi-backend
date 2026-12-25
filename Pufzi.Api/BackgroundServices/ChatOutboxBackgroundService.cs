using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Api.BackgroundServices;

public sealed class ChatOutboxBackgroundService
    : BackgroundService
{
    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly ILogger<
        ChatOutboxBackgroundService> _logger;

    public ChatOutboxBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<
            ChatOutboxBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Chat outbox background service started.");

        try
        {
            await ProcessOutboxAsync(stoppingToken);

            using var timer =
                new PeriodicTimer(
                    ChatOutboxProcessingPolicy
                        .PollInterval);

            while (await timer.WaitForNextTickAsync(
                       stoppingToken))
            {
                await ProcessOutboxAsync(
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
                "Chat outbox background service stopped.");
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
                        IChatOutboxProcessor>();

            var claimedCount =
                await processor.ProcessBatchAsync(
                    cancellationToken);

            if (claimedCount > 0)
            {
                _logger.LogInformation(
                    "Chat outbox batch completed. " +
                    "Claimed events: {Count}.",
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
            _logger.LogError(
                exception,
                "An error occurred while processing " +
                "the chat outbox.");
        }
    }
}