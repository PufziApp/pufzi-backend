using Microsoft.Extensions.Logging;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxProcessor
    : IChatOutboxProcessor
{
    private static readonly TimeSpan
        FinalizationTimeout =
            TimeSpan.FromSeconds(5);

    private readonly IChatOutboxLeaseStore
        _leaseStore;

    private readonly IChatRealtimeSender
        _realtimeSender;

    private readonly ChatOutboxLeaseHeartbeat
        _leaseHeartbeat;

    private readonly ILogger<ChatOutboxProcessor>
        _logger;

    private readonly ChatOutboxNotificationProcessor
        _notificationProcessor;

    public ChatOutboxProcessor(
        IChatOutboxLeaseStore leaseStore,
        IChatRealtimeSender realtimeSender,
        ChatOutboxLeaseHeartbeat leaseHeartbeat,
        ChatOutboxNotificationProcessor notificationProcessor,
        ILogger<ChatOutboxProcessor> logger)
    {
        _leaseStore = leaseStore;

        _realtimeSender = realtimeSender;

        _leaseHeartbeat = leaseHeartbeat;

        _notificationProcessor =
            notificationProcessor;

        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default)
    {
        var exhaustedCount =
            await _leaseStore
                .MarkExhaustedSignalREventsAsync(
                    cancellationToken);

        if (exhaustedCount > 0)
        {
            _logger.LogWarning(
                "Marked {Count} exhausted chat outbox " +
                "events as failed.",
                exhaustedCount);
        }

        var claimedCount = 0;

        for (var index = 0;
             index < ChatOutboxProcessingPolicy.BatchSize;
             index++)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var lease =
                await _leaseStore
                    .TryClaimNextSignalREventAsync(
                        cancellationToken);

            if (lease is null)
            {
                break;
            }

            claimedCount++;

            await ProcessLeaseAsync(
                lease,
                cancellationToken);
        }

        var notificationClaimedCount =
            await _notificationProcessor.ProcessBatchAsync(
                cancellationToken);

        return claimedCount + notificationClaimedCount;
    }

    private async Task ProcessLeaseAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken)
    {
        var eventId = lease.OutboxEvent.Id;

        if (!await _leaseStore
                .IsSignalRLeaseActiveAsync(
                    lease,
                    cancellationToken))
        {
            _logger.LogWarning(
                "Chat outbox event {EventId} skipped " +
                "because its lease is no longer active.",
                eventId);

            return;
        }

        using var leaseLostCancellation =
            new CancellationTokenSource();

        using var processingCancellation =
            CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken,
                    leaseLostCancellation.Token);

        using var heartbeatCancellation =
            CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken);

        var heartbeatTask =
            _leaseHeartbeat.RunAsync(
                lease,
                leaseLostCancellation,
                heartbeatCancellation.Token);

        Exception? processingError = null;

        try
        {
            await _realtimeSender.SendAsync(
                lease.OutboxEvent,
                processingCancellation.Token);
        }
        catch (Exception exception)
        {
            processingError = exception;
        }
        finally
        {
            try
            {
                await heartbeatCancellation
                    .CancelAsync();
            }
            finally
            {
                await heartbeatTask;
            }
        }

        if (leaseLostCancellation
            .IsCancellationRequested)
        {
            _logger.LogWarning(
                "Chat outbox event {EventId} was not " +
                "finalized because its lease was lost.",
                eventId);

            cancellationToken
                .ThrowIfCancellationRequested();

            return;
        }

        using var finalizationCancellation =
            new CancellationTokenSource(
                FinalizationTimeout);

        if (processingError is null)
        {
            await CompleteProcessingAsync(
                lease,
                finalizationCancellation.Token);
        }
        else
        {
            await FailProcessingAsync(
                lease,
                processingError,
                finalizationCancellation.Token);
        }

        cancellationToken
            .ThrowIfCancellationRequested();
    }

    private async Task CompleteProcessingAsync(
        ChatOutboxLease lease,
        CancellationToken cancellationToken)
    {
        var completed =
            await _leaseStore
                .TryMarkSignalRProcessedAsync(
                    lease,
                    cancellationToken);

        if (!completed)
        {
            _logger.LogWarning(
                "Unable to finalize SignalR processing " +
                "for chat outbox event {EventId}. " +
                "The lease is no longer valid.",
                lease.OutboxEvent.Id);

            return;
        }

        _logger.LogDebug(
            "SignalR processing completed for " +
            "chat outbox event {EventId}.",
            lease.OutboxEvent.Id);
    }

    private async Task FailProcessingAsync(
        ChatOutboxLease lease,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var recorded =
            await _leaseStore
                .TryFailSignalRAttemptAsync(
                    lease,
                    exception,
                    cancellationToken);

        if (!recorded)
        {
            _logger.LogWarning(
                "Unable to record failure for chat " +
                "outbox event {EventId}. " +
                "The lease is no longer valid.",
                lease.OutboxEvent.Id);

            return;
        }

        var attemptCount =
            lease.OutboxEvent.AttemptCount;

        if (attemptCount >=
            ChatOutboxProcessingPolicy.MaxAttempts)
        {
            _logger.LogError(
                "Chat outbox event {EventId} failed " +
                "permanently after {AttemptCount} attempts. " +
                "Error type: {ErrorType}.",
                lease.OutboxEvent.Id,
                attemptCount,
                exception.GetType().Name);

            return;
        }

        _logger.LogWarning(
            "Chat outbox event {EventId} scheduled for retry. " +
            "Attempt: {AttemptCount}. " +
            "Error type: {ErrorType}.",
            lease.OutboxEvent.Id,
            attemptCount,
            exception.GetType().Name);
    }
}