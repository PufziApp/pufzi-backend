using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Configuration;
using Pufzi.Infrastructure.Notifications;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Notifications.WebPush;

public sealed class WebPushDeliveryProcessor
    : IWebPushDeliveryProcessor
{
    private const int BatchSize = 20;

    private const int MaxAttempts = 5;

    private static readonly TimeSpan LockDuration =
        TimeSpan.FromMinutes(2);

    private static readonly TimeSpan SendTimeout =
        TimeSpan.FromSeconds(30);

    private readonly PufziDbContext _dbContext;

    private readonly IWebPushSender _sender;

    private readonly INotificationLocalizationService
        _localizationService;

    private readonly WebPushOptions _options;

    private readonly TimeProvider _timeProvider;

    private readonly ILogger<WebPushDeliveryProcessor>
        _logger;

    public WebPushDeliveryProcessor(
        PufziDbContext dbContext,
        IWebPushSender sender,
        INotificationLocalizationService localizationService,
        IOptions<WebPushOptions> options,
        TimeProvider timeProvider,
        ILogger<WebPushDeliveryProcessor> logger)
    {
        _dbContext = dbContext;

        _sender = sender;

        _localizationService = localizationService;

        _options = options.Value;

        _timeProvider = timeProvider;

        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return 0;
        }

        await MarkExhaustedDeliveriesAsync(
            cancellationToken);

        var claimedCount = 0;

        for (var index = 0; index < BatchSize; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var delivery =
                await ClaimDeliveryAsync(
                    cancellationToken);

            if (delivery is null)
            {
                break;
            }

            claimedCount++;

            await ProcessDeliveryAsync(
                delivery,
                cancellationToken);
        }

        return claimedCount;
    }

    private async Task<WebPushDelivery?> ClaimDeliveryAsync(
        CancellationToken cancellationToken)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var lockId = Guid.NewGuid();

        var lockedUntil =
            nowUtc.Add(LockDuration);

        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var candidates =
            await _dbContext.WebPushDeliveries
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "WebPushDeliveries"
                    WHERE "Status" = 1
                        AND "AvailableAt" <= {nowUtc}
                        AND "AttemptCount" < {MaxAttempts}
                        AND
                        (
                            "LockedUntil" IS NULL
                            OR "LockedUntil" <= {nowUtc}
                        )
                    ORDER BY "AvailableAt", "Id"
                    LIMIT 1
                    FOR UPDATE SKIP LOCKED
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        var delivery = candidates.SingleOrDefault();

        if (delivery is null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        var affectedRows =
            await _dbContext.WebPushDeliveries
                .Where(x =>
                    x.Id == delivery.Id &&
                    x.Status ==
                        NotificationDeliveryStatus.Pending)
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
                            x => x.AttemptCount + 1)
                        .SetProperty(
                            x => x.LastAttemptAt,
                            (DateTime?)nowUtc),
                    cancellationToken);

        if (affectedRows != 1)
        {
            return null;
        }

        await transaction.CommitAsync(
            cancellationToken);

        delivery.LockId = lockId;

        delivery.LockedUntil = lockedUntil;

        delivery.AttemptCount++;

        delivery.LastAttemptAt = nowUtc;

        return delivery;
    }

    private async Task ProcessDeliveryAsync(
        WebPushDelivery delivery,
        CancellationToken cancellationToken)
    {
        DateTime? expiresAtUtc = null;

        try
        {
            var notification =
                await _dbContext.Notifications
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == delivery.NotificationId,
                        cancellationToken);

            if (notification is null ||
                notification.Type !=
                    NotificationType.ChatMessageReceived ||
                !ChatNotificationPayload.TryRead(
                    notification.DataJson,
                    out var payload))
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "InvalidChatNotification",
                    null,
                    cancellationToken);

                return;
            }

            expiresAtUtc =
                NotificationExpirationPolicy
                    .GetExpiresAtUtc(notification);

            var nowUtc =
                _timeProvider.GetUtcNow().UtcDateTime;

            if (expiresAtUtc.Value <= nowUtc)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "NotificationExpired",
                    null,
                    cancellationToken);

                return;
            }

            var subscription =
                await _dbContext.WebPushSubscriptions
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x =>
                            x.Id ==
                                delivery.WebPushSubscriptionId &&
                            x.UserId == notification.UserId &&
                            x.IsActive &&
                            x.RegistrationVersion ==
                                delivery.SubscriptionRegistrationVersion &&
                            (
                                x.ExpiresAt == null ||
                                x.ExpiresAt > nowUtc
                            ),
                        cancellationToken);

            if (subscription is null)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "SubscriptionNotEligible",
                    null,
                    cancellationToken);

                return;
            }

            var renewed =
                await GetOwnedDeliveryQuery(delivery)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.LockedUntil,
                                (DateTime?)nowUtc.Add(
                                    LockDuration)),
                        cancellationToken);

            if (renewed != 1)
            {
                return;
            }

            var preferences =
                await _dbContext.NotificationPreferences
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.UserId == notification.UserId,
                        cancellationToken);

            if (!NotificationPreferenceEvaluator
                    .IsPushAllowed(
                        notification.Type,
                        preferences))
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "PushNotAllowed",
                    null,
                    cancellationToken);

                return;
            }

            if (!await ChatNotificationRecipientQuery
                    .IsNotificationEligibleAsync(
                        _dbContext,
                        notification,
                        _timeProvider.GetUtcNow().UtcDateTime,
                        cancellationToken))
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "ChatRecipientNoLongerEligible",
                    null,
                    cancellationToken);

                return;
            }

            var localized =
                _localizationService.Localize(
                    notification.Type,
                    notification.DataJson,
                    subscription.Language);

            var request = new WebPushSendRequest
            {
                NotificationId = notification.Id,

                Endpoint = subscription.Endpoint,

                P256dh = subscription.P256dh,

                Auth = subscription.Auth,

                Type = notification.Type.ToString(),

                Title = localized.Title,

                Message = NotificationPushPrivacy.GetMessage(
                    subscription.Language),

                BusinessId = notification.BusinessId,

                ConversationId = payload.ConversationId,

                ChatMessageId = payload.ChatMessageId,

                ExpiresAtUtc = expiresAtUtc.Value
            };

            if (!await GetOwnedDeliveryQuery(delivery)
                    .AnyAsync(cancellationToken))
            {
                return;
            }

            if (!await IsSubscriptionStillEligibleAsync(
                    subscription,
                    cancellationToken))
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "SubscriptionOrSessionChanged",
                    null,
                    cancellationToken);

                return;
            }

            using var timeoutSource =
                CancellationTokenSource
                    .CreateLinkedTokenSource(
                        cancellationToken);

            timeoutSource.CancelAfter(SendTimeout);

            var result =
                await _sender.SendAsync(
                    request,
                    timeoutSource.Token);

            switch (result.Status)
            {
                case WebPushSendStatus.Sent:

                    await CompleteWithSubscriptionUpdateAsync(
                        delivery,
                        subscription,
                        result,
                        deactivate: false,
                        cancellationToken);

                    break;

                case WebPushSendStatus.InvalidSubscription:

                    await CompleteWithSubscriptionUpdateAsync(
                        delivery,
                        subscription,
                        result,
                        deactivate: true,
                        cancellationToken);

                    break;

                case WebPushSendStatus.PermanentFailure:

                    await CompleteAsync(
                        delivery,
                        NotificationDeliveryStatus.Failed,
                        result.ErrorCode ?? "PermanentFailure",
                        result.HttpStatusCode,
                        cancellationToken);

                    break;

                case WebPushSendStatus.Disabled:

                case WebPushSendStatus.Expired:

                    await CompleteAsync(
                        delivery,
                        NotificationDeliveryStatus.Skipped,
                        result.ErrorCode ?? result.Status.ToString(),
                        result.HttpStatusCode,
                        cancellationToken);

                    break;

                default:

                    await ScheduleRetryAsync(
                        delivery,
                        result.ErrorCode ?? "TemporaryFailure",
                        result.HttpStatusCode,
                        result.RetryAfter,
                        expiresAtUtc,
                        cancellationToken);

                    break;
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            await ScheduleRetryAsync(
                delivery,
                "WebPushSendTimeout",
                null,
                null,
                expiresAtUtc,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Web Push delivery {DeliveryId} failed " +
                "with exception type {ExceptionType}.",
                delivery.Id,
                exception.GetType().Name);

            await ScheduleRetryAsync(
                delivery,
                exception.GetType().Name,
                null,
                null,
                expiresAtUtc,
                cancellationToken);
        }
    }

    private async Task<bool>
        IsSubscriptionStillEligibleAsync(
            WebPushSubscription subscription,
            CancellationToken cancellationToken)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return await _dbContext.WebPushSubscriptions
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.Id == subscription.Id &&
                    x.UserId == subscription.UserId &&
                    x.SessionId == subscription.SessionId &&
                    x.RegistrationVersion ==
                        subscription.RegistrationVersion &&
                    x.UpdatedAt == subscription.UpdatedAt &&
                    x.EndpointHash == subscription.EndpointHash &&
                    x.IsActive &&
                    x.User.IsActive &&
                    x.User.EmailConfirmed &&
                    (
                        x.ExpiresAt == null ||
                        x.ExpiresAt > nowUtc
                    ) &&
                    _dbContext.RefreshTokens.Any(r =>
                        r.UserId == x.UserId &&
                        r.SessionId == x.SessionId &&
                        r.RevokedAt == null &&
                        r.ExpiresAt > nowUtc),
                cancellationToken);
    }

    private IQueryable<WebPushDelivery>
        GetOwnedDeliveryQuery(
            WebPushDelivery delivery)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return _dbContext.WebPushDeliveries
            .Where(x =>
                x.Id == delivery.Id &&
                x.Status ==
                    NotificationDeliveryStatus.Pending &&
                x.LockId != null &&
                x.LockId == delivery.LockId &&
                x.LockedUntil > nowUtc &&
                x.AttemptCount == delivery.AttemptCount);
    }

    private async Task<int> CompleteAsync(
        WebPushDelivery delivery,
        NotificationDeliveryStatus status,
        string? errorCode,
        int? httpStatusCode,
        CancellationToken cancellationToken)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        return await GetOwnedDeliveryQuery(delivery)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        status)
                    .SetProperty(
                        x => x.CompletedAt,
                        (DateTime?)nowUtc)
                    .SetProperty(
                        x => x.LastError,
                        errorCode)
                    .SetProperty(
                        x => x.LastHttpStatusCode,
                        httpStatusCode)
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    private async Task CompleteWithSubscriptionUpdateAsync(
        WebPushDelivery delivery,
        WebPushSubscription subscription,
        WebPushSendResult result,
        bool deactivate,
        CancellationToken cancellationToken)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var completedCount =
            await CompleteAsync(
                delivery,
                deactivate
                    ? NotificationDeliveryStatus.Failed
                    : NotificationDeliveryStatus.Sent,
                deactivate
                    ? result.ErrorCode ?? "InvalidSubscription"
                    : null,
                result.HttpStatusCode,
                cancellationToken);

        if (completedCount != 1)
        {
            return;
        }

        var subscriptionQuery =
            _dbContext.WebPushSubscriptions
                .Where(x =>
                    x.Id == subscription.Id &&
                    x.UserId == subscription.UserId &&
                    x.SessionId == subscription.SessionId &&
                    x.RegistrationVersion ==
                        subscription.RegistrationVersion &&
                    x.UpdatedAt == subscription.UpdatedAt &&
                    x.IsActive);

        if (deactivate)
        {
            await subscriptionQuery
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.IsActive,
                            false)
                        .SetProperty(
                            x => x.DeactivatedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    cancellationToken);
        }
        else
        {
            await subscriptionQuery
                .Where(x =>
                    x.LastSuccessfulPushAt == null ||
                    x.LastSuccessfulPushAt < nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.LastSuccessfulPushAt,
                            (DateTime?)nowUtc),
                    cancellationToken);
        }

        await transaction.CommitAsync(
            cancellationToken);
    }

    private async Task ScheduleRetryAsync(
        WebPushDelivery delivery,
        string errorCode,
        int? httpStatusCode,
        TimeSpan? retryAfter,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken)
    {
        if (delivery.AttemptCount >= MaxAttempts)
        {
            await CompleteAsync(
                delivery,
                NotificationDeliveryStatus.Failed,
                errorCode,
                httpStatusCode,
                cancellationToken);

            return;
        }

        var delay = delivery.AttemptCount switch
        {
            1 => TimeSpan.FromMinutes(1),

            2 => TimeSpan.FromMinutes(2),

            3 => TimeSpan.FromMinutes(5),

            _ => TimeSpan.FromMinutes(15)
        };

        delay = delay.Add(
            TimeSpan.FromSeconds(
                Random.Shared.Next(0, 30)));

        if (retryAfter.HasValue &&
            retryAfter.Value > delay)
        {
            delay = retryAfter.Value;
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        if (expiresAtUtc.HasValue &&
            delay >= expiresAtUtc.Value - nowUtc)
        {
            await CompleteAsync(
                delivery,
                NotificationDeliveryStatus.Skipped,
                "NotificationExpiresBeforeRetry",
                httpStatusCode,
                cancellationToken);

            return;
        }

        if (delay > DateTime.MaxValue - nowUtc)
        {
            await CompleteAsync(
                delivery,
                NotificationDeliveryStatus.Failed,
                "InvalidRetryDelay",
                httpStatusCode,
                cancellationToken);

            return;
        }

        var availableAt =
            nowUtc.Add(delay);

        await GetOwnedDeliveryQuery(delivery)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.AvailableAt,
                        availableAt)
                    .SetProperty(
                        x => x.LastError,
                        errorCode)
                    .SetProperty(
                        x => x.LastHttpStatusCode,
                        httpStatusCode)
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    private async Task MarkExhaustedDeliveriesAsync(
        CancellationToken cancellationToken)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.WebPushDeliveries
            .Where(x =>
                x.Status ==
                    NotificationDeliveryStatus.Pending &&
                x.AttemptCount >= MaxAttempts &&
                (
                    x.LockedUntil == null ||
                    x.LockedUntil <= nowUtc
                ))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        NotificationDeliveryStatus.Failed)
                    .SetProperty(
                        x => x.CompletedAt,
                        (DateTime?)nowUtc)
                    .SetProperty(
                        x => x.LastError,
                        x => x.LastError ??
                            "MaximumAttemptsExceeded")
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }
}