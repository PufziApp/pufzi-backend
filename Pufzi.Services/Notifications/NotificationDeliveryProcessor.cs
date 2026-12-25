using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Configuration;
using Pufzi.Infrastructure.Notifications;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Procesează livrările individuale ale
/// notificărilor push prin Firebase.
/// </summary>
public sealed class NotificationDeliveryProcessor
    : INotificationDeliveryProcessor
{
    private const int BatchSize = 20;

    private const int MaxAttempts = 5;

    private static readonly TimeSpan LockDuration =
        TimeSpan.FromMinutes(2);

    private static readonly TimeSpan SendTimeout =
        TimeSpan.FromSeconds(30);

    private readonly PufziDbContext _dbContext;

    private readonly INotificationPushSender _pushSender;

    private readonly INotificationLocalizationService
        _localizationService;

    private readonly FirebaseOptions _firebaseOptions;

    private readonly ILogger<NotificationDeliveryProcessor>
        _logger;

    public NotificationDeliveryProcessor(
        PufziDbContext dbContext,
        INotificationPushSender pushSender,
        INotificationLocalizationService localizationService,
        IOptions<FirebaseOptions> firebaseOptions,
        ILogger<NotificationDeliveryProcessor> logger)
    {
        _dbContext = dbContext;
        _pushSender = pushSender;
        _localizationService = localizationService;
        _firebaseOptions = firebaseOptions.Value;
        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_firebaseOptions.Enabled)
        {
            return 0;
        }

        var processedCount = 0;

        for (var index = 0; index < BatchSize; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var delivery = await ClaimDeliveryAsync(
                cancellationToken);

            if (delivery is null)
            {
                break;
            }

            await ProcessDeliveryAsync(
                delivery,
                cancellationToken);

            processedCount++;
        }

        return processedCount;
    }

    private async Task<NotificationDelivery?> ClaimDeliveryAsync(
            CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var lockId = Guid.NewGuid();

        var lockedUntil = nowUtc.Add(LockDuration);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var deliveries =
            await _dbContext.NotificationDeliveries
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "NotificationDeliveries"
                    WHERE "Status" = 1
                      AND "AvailableAt" <= {nowUtc}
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

        var delivery = deliveries.SingleOrDefault();

        if (delivery is null)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        delivery.LockId = lockId;
        delivery.LockedUntil = lockedUntil;

        await _dbContext.NotificationDeliveries
            .Where(x => x.Id == delivery.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.LockId,
                        lockId)
                    .SetProperty(
                        x => x.LockedUntil,
                        lockedUntil)
                    .SetProperty(
                        x => x.AttemptCount,
                        x => x.AttemptCount + 1)
                    .SetProperty(
                        x => x.LastAttemptAt,
                        nowUtc),
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        delivery.AttemptCount++;
        delivery.LastAttemptAt = nowUtc;

        return delivery;
    }

    private async Task ProcessDeliveryAsync(
        NotificationDelivery delivery,
        CancellationToken cancellationToken)
    {
        try
        {
            if (delivery.AttemptCount > MaxAttempts)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Failed,
                    "MaximumAttemptsExceeded",
                    null,
                    cancellationToken);

                return;
            }

            var notification =
                await _dbContext.Notifications
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == delivery.NotificationId,
                        cancellationToken);

            if (notification is null)
            {
                return;
            }

            var expiresAtUtc =
                NotificationExpirationPolicy.GetExpiresAtUtc(
                    notification);

            if (expiresAtUtc <= DateTime.UtcNow)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "NotificationExpired",
                    null,
                    cancellationToken);

                return;
            }

            var device =
                await _dbContext.UserDevices
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == delivery.UserDeviceId,
                        cancellationToken);

            if (device is null ||
                !device.IsActive ||
                device.UserId != notification.UserId)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "DeviceNotEligible",
                    null,
                    cancellationToken);

                return;
            }

            var sessionIsActive =
                device.SessionId.HasValue &&
                device.SessionId.Value != Guid.Empty &&
                await _dbContext.RefreshTokens
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.UserId == device.UserId &&
                            x.SessionId == device.SessionId.Value &&
                            x.RevokedAt == null &&
                            x.ExpiresAt > DateTime.UtcNow &&
                            x.User.IsActive &&
                            x.User.EmailConfirmed,
                        cancellationToken);

            if (!sessionIsActive)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "DeviceSessionNotActive",
                    null,
                    cancellationToken);

                return;
            }

            var preferences =
                await _dbContext.NotificationPreferences
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.UserId == notification.UserId,
                        cancellationToken);

            if (!NotificationPreferenceEvaluator.IsPushAllowed(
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

            var isValid =
                await NotificationReminderValidator.IsValidAsync(
                    _dbContext,
                    notification,
                    cancellationToken);

            if (!isValid)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "ReminderNoLongerValid",
                    null,
                    cancellationToken);

                return;
            }

            var localized =
                _localizationService.Localize(
                    notification.Type,
                    notification.DataJson,
                    device.Language);

            ChatNotificationPayload? chatPayload = null;

            if (notification.Type ==
                    NotificationType.ChatMessageReceived &&
                !ChatNotificationPayload.TryRead(
                    notification.DataJson,
                    out chatPayload))
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "InvalidChatNotificationPayload",
                    null,
                    cancellationToken);

                return;
            }

            var request = new NotificationPushRequest
            {
                NotificationId = notification.Id,

                FcmToken = device.FcmToken,

                Type = notification.Type.ToString(),

                Title = localized.Title,

                Message = NotificationPushPrivacy.GetMessage(device.Language),

                BusinessId = notification.BusinessId,

                BookingId = notification.BookingId,

                ExpiresAtUtc = expiresAtUtc,
                
                ConversationId = chatPayload?.ConversationId,

                ChatMessageId = chatPayload?.ChatMessageId,
            };

            var nowUtc = DateTime.UtcNow;

            var affectedRows =
                await GetOwnedDeliveryQuery(delivery)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.LockedUntil,
                                nowUtc.Add(LockDuration)),
                        cancellationToken);

            if (affectedRows == 0)
            {
                return;
            }

            var validationTimeUtc = DateTime.UtcNow;

            var deviceStillEligible =
                await _dbContext.UserDevices
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.Id == device.Id &&
                            x.UserId == device.UserId &&
                            x.SessionId == device.SessionId &&
                            x.FcmToken == device.FcmToken &&
                            x.RegistrationVersion ==
                                device.RegistrationVersion &&
                            x.UpdatedAt == device.UpdatedAt &&
                            x.IsActive &&
                            x.User.IsActive &&
                            x.User.EmailConfirmed &&
                            _dbContext.RefreshTokens.Any(r =>
                                r.UserId == x.UserId &&
                                r.SessionId == x.SessionId &&
                                r.RevokedAt == null &&
                                r.ExpiresAt > validationTimeUtc),
                        cancellationToken);

            if (!deviceStillEligible)
            {
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "DeviceRegistrationChanged",
                    null,
                    cancellationToken);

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
                await CompleteAsync(
                    delivery,
                    NotificationDeliveryStatus.Skipped,
                    "ChatRecipientNoLongerEligible",
                    null,
                    cancellationToken);

                return;
            }

            using var timeoutSource =
                CancellationTokenSource
                    .CreateLinkedTokenSource(
                        cancellationToken);

            timeoutSource.CancelAfter(SendTimeout);

            var result = await _pushSender.SendAsync(
                request,
                timeoutSource.Token);

            switch (result.Status)
            {
                case NotificationPushStatus.Sent:

                    await CompleteAsync(
                        delivery,
                        NotificationDeliveryStatus.Sent,
                        null,
                        result.ProviderMessageId,
                        cancellationToken);

                    break;

                case NotificationPushStatus.InvalidToken:

                    await HandleInvalidTokenAsync(
                        delivery,
                        device,
                        result.ErrorCode,
                        cancellationToken);

                    break;

                case NotificationPushStatus.PermanentFailure:

                    await CompleteAsync(
                        delivery,
                        NotificationDeliveryStatus.Failed,
                        result.ErrorCode
                            ?? "PermanentFailure",
                        null,
                        cancellationToken);

                    break;

                case NotificationPushStatus.Disabled:

                    await CompleteAsync(
                        delivery,
                        NotificationDeliveryStatus.Skipped,
                        "FirebaseDisabled",
                        null,
                        cancellationToken);

                    break;

                default:

                    await ScheduleRetryAsync(
                        delivery,
                        result.ErrorCode
                            ?? "TemporaryFailure",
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
                "PushSendTimeout",
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Push delivery {DeliveryId} failed " +
                "with exception type {ExceptionType}.",
                delivery.Id,
                exception.GetType().Name);

            await ScheduleRetryAsync(
                delivery,
                exception.GetType().Name,
                cancellationToken);
        }
    }

    private IQueryable<NotificationDelivery>
        GetOwnedDeliveryQuery(
            NotificationDelivery delivery)
    {
        var nowUtc = DateTime.UtcNow;

        return _dbContext.NotificationDeliveries
            .Where(x =>
                x.Id == delivery.Id &&
                x.Status ==
                    NotificationDeliveryStatus.Pending &&
                x.LockId == delivery.LockId &&
                x.LockedUntil > nowUtc);
    }

    private async Task<int> CompleteAsync(
        NotificationDelivery delivery,
        NotificationDeliveryStatus status,
        string? errorCode,
        string? providerMessageId,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        return await GetOwnedDeliveryQuery(delivery)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        status)
                    .SetProperty(
                        x => x.CompletedAt,
                        nowUtc)
                    .SetProperty(
                        x => x.LastError,
                        LimitLength(errorCode, 2000))
                    .SetProperty(
                        x => x.ProviderMessageId,
                        LimitLength(providerMessageId, 512))
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    private async Task HandleInvalidTokenAsync(
        NotificationDelivery delivery,
        UserDevice device,
        string? errorCode,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var affectedRows = await CompleteAsync(
            delivery,
            NotificationDeliveryStatus.Failed,
            errorCode ?? "InvalidToken",
            null,
            cancellationToken);

        if (affectedRows == 0)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            return;
        }

        await _dbContext.UserDevices
            .Where(x =>
                x.Id == device.Id &&
                x.UserId == device.UserId &&
                x.SessionId == device.SessionId &&
                x.RegistrationVersion == device.RegistrationVersion &&
                x.FcmToken == device.FcmToken &&
                x.UpdatedAt == device.UpdatedAt &&
                x.IsActive)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.IsActive,
                        false)
                    .SetProperty(
                        x => x.UpdatedAt,
                        nowUtc),
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);
    }

    private async Task ScheduleRetryAsync(
        NotificationDelivery delivery,
        string errorCode,
        CancellationToken cancellationToken)
    {
        if (delivery.AttemptCount >= MaxAttempts)
        {
            await CompleteAsync(
                delivery,
                NotificationDeliveryStatus.Failed,
                errorCode,
                null,
                cancellationToken);

            return;
        }

        var delay = delivery.AttemptCount switch
        {
            0 or 1 => TimeSpan.FromMinutes(1),

            2 => TimeSpan.FromMinutes(2),

            3 => TimeSpan.FromMinutes(5),

            _ => TimeSpan.FromMinutes(15)
        };

        var availableAt = DateTime.UtcNow
            .Add(delay)
            .AddSeconds(Random.Shared.Next(0, 30));

        await GetOwnedDeliveryQuery(delivery)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.AvailableAt,
                        availableAt)
                    .SetProperty(
                        x => x.LastError,
                        LimitLength(errorCode, 2000))
                    .SetProperty(
                        x => x.LockId,
                        (Guid?)null)
                    .SetProperty(
                        x => x.LockedUntil,
                        (DateTime?)null),
                cancellationToken);
    }

    private static string? LimitLength(
        string? value,
        int maxLength)
    {
        if (value is null ||
            value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }
}