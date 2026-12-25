using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxLeaseHeartbeat
{
    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly TimeProvider
        _timeProvider;

    private readonly ILogger<
        ChatOutboxLeaseHeartbeat> _logger;

    public ChatOutboxLeaseHeartbeat(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<
            ChatOutboxLeaseHeartbeat> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task RunAsync(
        ChatOutboxLease lease,
        CancellationTokenSource leaseLostCancellation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lease);

        ArgumentNullException.ThrowIfNull(
            leaseLostCancellation);

        using var timer =
            new PeriodicTimer(
                ChatOutboxProcessingPolicy
                    .LeaseRenewInterval,
                _timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(
                       cancellationToken))
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var leaseStore =
                    scope.ServiceProvider
                        .GetRequiredService<
                            IChatOutboxLeaseStore>();

                var renewed =
                    await leaseStore
                        .TryRenewSignalRLeaseAsync(
                            lease,
                            cancellationToken);

                if (renewed)
                {
                    continue;
                }

                _logger.LogWarning(
                    "Chat outbox lease lost for event {EventId}.",
                    lease.OutboxEvent.Id);

                await leaseLostCancellation.CancelAsync();

                return;
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unable to renew chat outbox lease " +
                "for event {EventId}.",
                lease.OutboxEvent.Id);

            await leaseLostCancellation.CancelAsync();
        }
    }
}