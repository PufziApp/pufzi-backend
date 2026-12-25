using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Notifications;
using Pufzi.Services.Notifications.WebPush;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Procesează mesajele din Transactional Outbox
/// și gestionează livrarea, retry-urile și blocarea
/// concurentă a mesajelor.
/// </summary>
public sealed class NotificationOutboxProcessor
    : INotificationOutboxProcessor
{
    private const int BatchSize = 20;

    private const int MaxAttempts = 6;

    private static readonly TimeSpan LockDuration =
        TimeSpan.FromMinutes(2);

    private static readonly TimeSpan DeliveryTimeout =
        TimeSpan.FromSeconds(30);

    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30)
    ];

    private readonly PufziDbContext _dbContext;

    private readonly INotificationRealtimeSender
        _realtimeSender;

    private readonly INotificationDeliveryService
        _deliveryService;

    private readonly ILogger<NotificationOutboxProcessor>
        _logger;

    private readonly IWebPushDeliveryService
        _webPushDeliveryService;

    public NotificationOutboxProcessor(
        PufziDbContext dbContext,
        INotificationRealtimeSender realtimeSender,
        INotificationDeliveryService deliveryService,
        IWebPushDeliveryService webPushDeliveryService,
        ILogger<NotificationOutboxProcessor> logger)
    {
        _dbContext = dbContext;

        _realtimeSender = realtimeSender;

        _deliveryService = deliveryService;

        _webPushDeliveryService =
            webPushDeliveryService;

        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default)
    {
        await MarkExhaustedMessagesAsync(
            cancellationToken);

        var processedCount = 0;

        for (var index = 0; index < BatchSize; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var message = await ClaimNextMessageAsync(
                cancellationToken);

            if (message is null)
            {
                break;
            }

            await ProcessMessageAsync(
                message,
                cancellationToken);

            processedCount++;
        }

        return processedCount;
    }

    /// <summary>
    /// Preia atomic următorul mesaj disponibil.
    /// Mesajele blocate de alte instanțe sunt ignorate.
    /// </summary>
    private async Task<NotificationOutbox?>
        ClaimNextMessageAsync(
            CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var lockId = Guid.NewGuid();

        var lockedUntil =
            nowUtc.Add(LockDuration);

        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(cancellationToken);

        var messages =
            await _dbContext.NotificationOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "NotificationOutbox"
                    WHERE "ProcessedAt" IS NULL
                      AND "FailedAt" IS NULL
                      AND "AvailableAt" <= {nowUtc}
                      AND "AttemptCount" < {MaxAttempts}
                      AND (
                          "LockedUntil" IS NULL
                          OR "LockedUntil" <= {nowUtc}
                      )
                    ORDER BY "AvailableAt", "CreatedAt", "Id"
                    LIMIT 1
                    FOR UPDATE SKIP LOCKED
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        var message = messages.FirstOrDefault();

        if (message is null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        var affectedRows =
            await _dbContext.NotificationOutbox
                .Where(x => x.Id == message.Id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)lockId)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)lockedUntil)
                        .SetProperty(
                            x => x.AttemptCount,
                            x => x.AttemptCount + 1),
                    cancellationToken);

        if (affectedRows != 1)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            return null;
        }

        await transaction.CommitAsync(
            cancellationToken);

        message.LockId = lockId;

        message.LockedUntil = lockedUntil;

        message.AttemptCount++;

        return message;
    }

    /// <summary>
    /// Procesează livrarea unei notificări
    /// către utilizatorul destinatar.
    /// </summary>
    private async Task ProcessMessageAsync(
        NotificationOutbox message,
        CancellationToken cancellationToken)
    {
        try
        {
            var notification =
                await _dbContext.Notifications
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == message.NotificationId,
                        cancellationToken);

            if (notification is null)
            {
                return;
            }

            var isValid =
                await NotificationReminderValidator.IsValidAsync(
                    _dbContext,
                    notification,
                    cancellationToken);

            if (!isValid)
            {
                await MarkAsProcessedAsync(
                    message,
                    cancellationToken);

                _logger.LogInformation(
                    "Notification {NotificationId} was skipped " +
                    "because the booking reminder is no longer valid.",
                    notification.Id);

                return;
            }

            if (notification.Type ==
                    NotificationType.ChatMessageReceived &&
                !await ChatNotificationRecipientQuery
                    .IsNotificationEligibleAsync(
                        _dbContext,
                        notification,
                        DateTime.UtcNow,
                        cancellationToken))
            {
                await MarkAsProcessedAsync(
                    message,
                    cancellationToken);

                _logger.LogDebug(
                    "Chat notification {NotificationId} was skipped " +
                    "because the recipient is no longer eligible.",
                    notification.Id);

                return;
            }

            if (message.SignalRProcessedAt is null)
            {
                var ownsLock =
                    await GetOwnedMessageQuery(message)
                        .AnyAsync(cancellationToken);

                if (!ownsLock)
                {
                    return;
                }

                await _realtimeSender
                    .SendNotificationReceivedAsync(
                        notification.UserId,
                        notification.Id,
                        cancellationToken)
                    .WaitAsync(
                        DeliveryTimeout,
                        cancellationToken);

                await _realtimeSender
                    .SendUnreadCountChangedAsync(
                        notification.UserId,
                        cancellationToken)
                    .WaitAsync(
                        DeliveryTimeout,
                        cancellationToken);

                var signalRProcessedAt =
                    DateTime.UtcNow;

                var updatedRows =
                    await GetOwnedMessageQuery(message)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    x => x.SignalRProcessedAt,
                                    (DateTime?)signalRProcessedAt),
                            cancellationToken);

                if (updatedRows == 0)
                {
                    return;
                }
            }

            var ownsDeliveryLock =
                await GetOwnedMessageQuery(message)
                    .AnyAsync(cancellationToken);

                        if (!ownsDeliveryLock)
                        {
                            return;
                        }

                await _deliveryService.CreateDeliveriesAsync(
                    notification.Id,
                    cancellationToken);

                await _webPushDeliveryService.CreateDeliveriesAsync(
                    notification.Id,
                    cancellationToken);

                await MarkAsProcessedAsync(
                    message,
                    cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Notification outbox message {OutboxId} " +
                "failed on attempt {AttemptCount}.",
                message.Id,
                message.AttemptCount);

            await HandleFailureAsync(
                message,
                exception,
                cancellationToken);
        }
    }

    /// <summary>
    /// Marchează mesajul ca procesat și eliberează lock-ul.
    /// </summary>
    private async Task MarkAsProcessedAsync(
        NotificationOutbox message,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var affectedRows =
            await GetOwnedMessageQuery(message)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.ProcessedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null)
                        .SetProperty(
                            x => x.LastError,
                            (string?)null),
                    cancellationToken);

        if (affectedRows > 0)
        {
            _logger.LogDebug(
                "Notification outbox message {OutboxId} " +
                "was processed successfully.",
                message.Id);
        }
    }

    /// <summary>
    /// Programează următoarea încercare sau marchează
    /// mesajul ca eșuat definitiv.
    /// </summary>
    private async Task HandleFailureAsync(
        NotificationOutbox message,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var lastError =
            exception.GetType().Name;

        if (message.AttemptCount >= MaxAttempts)
        {
            var affectedRows =
                await GetOwnedMessageQuery(message)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.FailedAt,
                                (DateTime?)nowUtc)
                            .SetProperty(
                                x => x.LastError,
                                lastError)
                            .SetProperty(
                                x => x.LockId,
                                (Guid?)null)
                            .SetProperty(
                                x => x.LockedUntil,
                                (DateTime?)null),
                        cancellationToken);

            if (affectedRows > 0)
            {
                _logger.LogError(
                    "Notification outbox message {OutboxId} " +
                    "exhausted all delivery attempts.",
                    message.Id);
            }

            return;
        }

        var retryDelay =
            RetryDelays[message.AttemptCount - 1];

        var availableAt =
            nowUtc.Add(retryDelay);

        var updatedRows =
            await GetOwnedMessageQuery(message)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.AvailableAt,
                            availableAt)
                        .SetProperty(
                            x => x.LastError,
                            lastError)
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null),
                    cancellationToken);

        if (updatedRows > 0)
        {
            _logger.LogWarning(
                "Notification outbox message {OutboxId} " +
                "will be retried at {AvailableAt}.",
                message.Id,
                availableAt);
        }
    }

    /// <summary>
    /// Marchează mesajele care au epuizat încercările,
    /// inclusiv după oprirea neașteptată a aplicației.
    /// </summary>
    private async Task MarkExhaustedMessagesAsync(
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var affectedRows =
            await _dbContext.NotificationOutbox
                .Where(x =>
                    x.ProcessedAt == null &&
                    x.FailedAt == null &&
                    x.AttemptCount >= MaxAttempts &&
                    (
                        x.LockedUntil == null ||
                        x.LockedUntil <= nowUtc
                    ))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.FailedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.LastError,
                            x => x.LastError ??
                                "Maximum delivery attempts exceeded.")
                        .SetProperty(
                            x => x.LockId,
                            (Guid?)null)
                        .SetProperty(
                            x => x.LockedUntil,
                            (DateTime?)null),
                    cancellationToken);

        if (affectedRows > 0)
        {
            _logger.LogWarning(
                "{Count} notification outbox messages " +
                "were marked as failed.",
                affectedRows);
        }
    }

    /// <summary>
    /// Selectează mesajul numai dacă procesarea curentă
    /// deține încă un lock valid asupra acestuia.
    /// </summary>
    private IQueryable<NotificationOutbox>
        GetOwnedMessageQuery(
            NotificationOutbox message)
    {
        var nowUtc = DateTime.UtcNow;

        return _dbContext.NotificationOutbox
            .Where(x =>
                x.Id == message.Id &&
                x.LockId == message.LockId &&
                x.LockedUntil > nowUtc &&
                x.ProcessedAt == null &&
                x.FailedAt == null);
    }
}