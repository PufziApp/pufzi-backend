using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Data.Database;
using Pufzi.Infrastructure.Configuration;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Generează livrările individuale pentru
/// dispozitivele eligibile ale utilizatorilor.
/// </summary>
public sealed class NotificationDeliveryService
    : INotificationDeliveryService
{
    private readonly PufziDbContext _dbContext;

    private readonly FirebaseOptions _firebaseOptions;

    private readonly ILogger<NotificationDeliveryService>
        _logger;

    public NotificationDeliveryService(
        PufziDbContext dbContext,
        IOptions<FirebaseOptions> firebaseOptions,
        ILogger<NotificationDeliveryService> logger)
    {
        _dbContext = dbContext;
        _firebaseOptions = firebaseOptions.Value;
        _logger = logger;
    }

    public async Task<int> CreateDeliveriesAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Notification identifier is invalid.",
                nameof(notificationId));
        }

        if (!_firebaseOptions.Enabled)
        {
            return 0;
        }

        var notification =
            await _dbContext.Notifications
                .AsNoTracking()
                .Where(x => x.Id == notificationId)
                .Select(x => new
                {
                    x.Id,
                    x.UserId,
                    x.Type
                })
                .SingleOrDefaultAsync(
                    cancellationToken);

        if (notification is null)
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

        var nowUtc = DateTime.UtcNow;

        var createdCount =
            await _dbContext.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO "NotificationDeliveries"
                    (
                        "Id",
                        "NotificationId",
                        "UserDeviceId",
                        "Status",
                        "AttemptCount",
                        "CreatedAt",
                        "AvailableAt"
                    )
                    SELECT
                        gen_random_uuid(),
                        n."Id",
                        d."Id",
                        1,
                        0,
                        {nowUtc},
                        {nowUtc}
                    FROM "Notifications" n
                    INNER JOIN "UserDevices" d
                        ON d."UserId" = n."UserId"
                    WHERE n."Id" = {notificationId}
                        AND d."IsActive" = TRUE
                        AND d."FcmToken" <> ''
                        AND d."SessionId" IS NOT NULL
                        AND EXISTS
                    (
                        SELECT 1
                        FROM "RefreshTokens" r
                        INNER JOIN "Users" u
                            ON u."Id" = r."UserId"
                        WHERE r."UserId" = d."UserId"
                          AND r."SessionId" = d."SessionId"
                          AND r."RevokedAt" IS NULL
                          AND r."ExpiresAt" > {nowUtc}
                          AND u."IsActive" = TRUE
                          AND u."EmailConfirmed" = TRUE
                    )
                    ON CONFLICT
                    (
                        "NotificationId",
                        "UserDeviceId"
                    )
                    DO NOTHING
                    """,
                    cancellationToken);

        if (createdCount > 0)
        {
            _logger.LogDebug(
                "Created {Count} push deliveries " +
                "for notification {NotificationId}.",
                createdCount,
                notificationId);
        }

        return createdCount;
    }
}