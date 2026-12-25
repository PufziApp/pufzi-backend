using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Configuration;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Notifications.WebPush;

public sealed class WebPushDeliveryService
    : IWebPushDeliveryService
{
    private readonly PufziDbContext
        _dbContext;

    private readonly WebPushOptions
        _options;

    private readonly TimeProvider
        _timeProvider;

    private readonly ILogger<WebPushDeliveryService>
        _logger;

    public WebPushDeliveryService(
        PufziDbContext dbContext,
        IOptions<WebPushOptions> options,
        TimeProvider timeProvider,
        ILogger<WebPushDeliveryService> logger)
    {
        _dbContext = dbContext;

        _options = options.Value;

        _timeProvider = timeProvider;

        _logger = logger;
    }

    public async Task<int> CreateDeliveriesAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid notification identifier.");
        }

        if (!_options.Enabled)
        {
            return 0;
        }

        var notification =
            await _dbContext.Notifications
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == notificationId,
                    cancellationToken);

        if (notification is null ||
            notification.Type !=
                NotificationType.ChatMessageReceived)
        {
            return 0;
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        if (!await ChatNotificationRecipientQuery
                .IsNotificationEligibleAsync(
                    _dbContext,
                    notification,
                    nowUtc,
                    cancellationToken))
        {
            return 0;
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
            return 0;
        }

        nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var createdCount =
            await _dbContext.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO "WebPushDeliveries"
                    (
                        "Id",
                        "NotificationId",
                        "WebPushSubscriptionId",
                        "SubscriptionRegistrationVersion",
                        "Status",
                        "AttemptCount",
                        "CreatedAt",
                        "AvailableAt"
                    )
                    SELECT
                        gen_random_uuid(),
                        n."Id",
                        s."Id",
                        s."RegistrationVersion",
                        1,
                        0,
                        {nowUtc},
                        {nowUtc}
                    FROM "Notifications" n
                    INNER JOIN "WebPushSubscriptions" s
                        ON s."UserId" = n."UserId"
                    WHERE n."Id" = {notificationId}
                        AND s."IsActive" = TRUE
                        AND s."RegistrationVersion" > 0
                        AND
                        (
                            s."ExpiresAt" IS NULL
                            OR s."ExpiresAt" > {nowUtc}
                        )
                        AND EXISTS
                        (
                            SELECT 1
                            FROM "RefreshTokens" r
                            INNER JOIN "Users" u
                                ON u."Id" = r."UserId"
                            WHERE r."UserId" = s."UserId"
                                AND r."SessionId" = s."SessionId"
                                AND r."RevokedAt" IS NULL
                                AND r."ExpiresAt" > {nowUtc}
                                AND u."IsActive" = TRUE
                                AND u."EmailConfirmed" = TRUE
                        )
                    ON CONFLICT
                    (
                        "NotificationId",
                        "WebPushSubscriptionId"
                    )
                    DO NOTHING
                    """,
                    cancellationToken);

        if (createdCount > 0)
        {
            _logger.LogDebug(
                "Created {Count} Web Push deliveries " +
                "for notification {NotificationId}.",
                createdCount,
                notificationId);
        }

        return createdCount;
    }
}