using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pufzi.Data.Database;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxNotificationProcessor
{
    private static readonly TimeSpan
        ProcessingTimeout =
            TimeSpan.FromSeconds(30);

    private static readonly TimeSpan
        FinalizationTimeout =
            TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory
        _scopeFactory;

    private readonly ILogger<
        ChatOutboxNotificationProcessor> _logger;

    public ChatOutboxNotificationProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<ChatOutboxNotificationProcessor> logger)
    {
        _scopeFactory = scopeFactory;

        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default)
    {
        await using (
            var scope = _scopeFactory.CreateAsyncScope())
        {
            var leaseStore =
                scope.ServiceProvider
                    .GetRequiredService<
                        IChatOutboxLeaseStore>();

            var exhaustedCount =
                await leaseStore
                    .MarkExhaustedNotificationEventsAsync(
                        cancellationToken);

            if (exhaustedCount > 0)
            {
                _logger.LogWarning(
                    "Marked {Count} exhausted chat " +
                    "notification events as failed.",
                    exhaustedCount);
            }
        }

        var claimedCount = 0;

        for (var index = 0;
             index < ChatOutboxProcessingPolicy.BatchSize;
             index++)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var dbContext =
                scope.ServiceProvider
                    .GetRequiredService<PufziDbContext>();

            var leaseStore =
                scope.ServiceProvider
                    .GetRequiredService<
                        IChatOutboxLeaseStore>();

            var notificationService =
                scope.ServiceProvider
                    .GetRequiredService<
                        IChatNotificationService>();

            var lease =
                await leaseStore
                    .TryClaimNextNotificationEventAsync(
                        cancellationToken);

            if (lease is null)
            {
                break;
            }

            claimedCount++;

            await ProcessLeaseAsync(
                dbContext,
                leaseStore,
                notificationService,
                lease,
                cancellationToken);
        }

        return claimedCount;
    }

    private async Task ProcessLeaseAsync(
        PufziDbContext dbContext,
        IChatOutboxLeaseStore leaseStore,
        IChatNotificationService notificationService,
        ChatOutboxLease lease,
        CancellationToken cancellationToken)
    {
        using var processingCancellation =
            CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken);

        processingCancellation.CancelAfter(
            ProcessingTimeout);

        var processingToken =
            processingCancellation.Token;

        try
        {
            await using var transaction =
                await dbContext.Database
                    .BeginTransactionAsync(
                        processingToken);

            var ownsLease =
                await leaseStore
                    .IsNotificationLeaseActiveAsync(
                        lease,
                        processingToken);

            if (!ownsLease)
            {
                return;
            }

            var context =
                await notificationService.PrepareAsync(
                    lease.OutboxEvent,
                    processingToken);

            var recipientCount = 0;

            if (context is not null)
            {
                recipientCount =
                    await notificationService.PublishAsync(
                        context,
                        processingToken);
            }

            await dbContext.SaveChangesAsync(
                processingToken);

            var completed =
                await leaseStore
                    .TryMarkNotificationsProcessedAsync(
                        lease,
                        processingToken);

            if (!completed)
            {
                _logger.LogWarning(
                    "Chat notification event {EventId} " +
                    "was not finalized because its " +
                    "lease was lost.",
                    lease.OutboxEvent.Id);

                // Tranzacția neconfirmată va fi
                // anulată la DisposeAsync.
                return;
            }

            await transaction.CommitAsync(
                processingToken);

            _logger.LogDebug(
                "Chat notification event {EventId} " +
                "completed for {RecipientCount} recipients.",
                lease.OutboxEvent.Id,
                recipientCount);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            await FailProcessingAsync(
                leaseStore,
                lease,
                exception);
        }
    }

    private async Task FailProcessingAsync(
        IChatOutboxLeaseStore leaseStore,
        ChatOutboxLease lease,
        Exception exception)
    {
        using var finalizationCancellation =
            new CancellationTokenSource(
                FinalizationTimeout);

        var recorded =
            await leaseStore
                .TryFailNotificationAttemptAsync(
                    lease,
                    exception,
                    finalizationCancellation.Token);

        if (!recorded)
        {
            _logger.LogWarning(
                "Unable to record notification failure " +
                "for event {EventId}. " +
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
                "Chat notification event {EventId} " +
                "failed permanently after {AttemptCount} " +
                "attempts. Error type: {ExceptionType}.",
                lease.OutboxEvent.Id,
                attemptCount,
                exception.GetType().Name);

            return;
        }

        _logger.LogWarning(
            "Chat notification event {EventId} " +
            "scheduled for retry. Attempt: {AttemptCount}. " +
            "Error type: {ExceptionType}.",
            lease.OutboxEvent.Id,
            attemptCount,
            exception.GetType().Name);
    }
}