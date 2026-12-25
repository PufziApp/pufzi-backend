using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pufzi.Contracts.Notifications.Requests;
using Pufzi.Contracts.Notifications.Responses;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Notifications;

public class NotificationService : INotificationService
{
    private readonly PufziDbContext _dbContext;
    private readonly INotificationLocalizationService _localizationService;
    private readonly INotificationRealtimeSender _realtimeSender;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        PufziDbContext dbContext,
        INotificationLocalizationService localizationService,
        INotificationRealtimeSender realtimeSender,
        ILogger<NotificationService> logger)
    {
        _dbContext = dbContext;
        _localizationService = localizationService;
        _realtimeSender = realtimeSender;
        _logger = logger;
    }

    public async Task<NotificationListResponse> GetMyNotificationsAsync(
        Guid userId,
        int page,
        int pageSize,
        string language,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateLanguage(language);

        if (page is < 1 or > 1_000_000)
            throw new ArgumentException(
                "Numărul paginii este invalid.");

        if (pageSize is < 1 or > 100)
            throw new ArgumentException(
                "Dimensiunea paginii trebuie să fie între 1 și 100.");

        var query = _dbContext.Notifications
            .AsNoTracking()
            .Where(x => x.UserId == userId);

        var totalCount = await query.CountAsync(cancellationToken);

        var unreadCount = await query.CountAsync(
            x => !x.IsRead,
            cancellationToken);

        var notifications = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = notifications
            .Select(notification =>
            {
                var localized = _localizationService.Localize(
                    notification.Type,
                    notification.DataJson,
                    language);

                ChatNotificationPayload? chatPayload = null;

                if (notification.Type ==
                        NotificationType.ChatMessageReceived)
                {
                    ChatNotificationPayload.TryRead(
                        notification.DataJson,
                        out chatPayload);
                }

                return new NotificationResponse
                {
                    Id = notification.Id,
                    Type = notification.Type.ToString(),
                    Title = localized.Title,
                    Message = localized.Message,
                    BusinessId = notification.BusinessId,
                    BookingId = notification.BookingId,
                    IsRead = notification.IsRead,
                    ReadAt = notification.ReadAt,
                    CreatedAt = notification.CreatedAt,
                    ConversationId = chatPayload?.ConversationId,
                    ChatMessageId = chatPayload?.ChatMessageId,
                };
            })
            .ToList();

        return new NotificationListResponse
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            UnreadCount = unreadCount
        };
    }

    public async Task<UnreadNotificationCountResponse> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        var count = await _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(
                x => x.UserId == userId && !x.IsRead,
                cancellationToken);

        return new UnreadNotificationCountResponse
        {
            Count = count
        };
    }

    public async Task MarkAsReadAsync(
    Guid userId,
    Guid notificationId,
    CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateId(notificationId, "Notificarea");

        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(
                x => x.Id == notificationId && x.UserId == userId,
                cancellationToken);

        if (notification is null)
            throw new KeyNotFoundException(
                "Notificarea nu a fost găsită.");

        if (notification.IsRead)
            return;

        notification.IsRead = true;
        notification.ReadAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await NotifyUnreadCountChangedAsync(userId);
    }

    public async Task MarkAllAsReadAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        var nowUtc = DateTime.UtcNow;

        var affectedRows = await _dbContext.Notifications
            .Where(x => x.UserId == userId && !x.IsRead)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.IsRead, true)
                    .SetProperty(x => x.ReadAt, nowUtc),
                cancellationToken);

        if (affectedRows > 0)
        {
            await NotifyUnreadCountChangedAsync(userId);
        }
    }

    public async Task DeleteNotificationAsync(
    Guid userId,
    Guid notificationId,
    CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateId(notificationId, "Notificarea");

        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(
                x => x.Id == notificationId && x.UserId == userId,
                cancellationToken);

        if (notification is null)
            throw new KeyNotFoundException(
                "Notificarea nu a fost găsită.");

        _dbContext.Notifications.Remove(notification);

        await _dbContext.SaveChangesAsync(cancellationToken);

        await NotifyUnreadCountChangedAsync(userId);
    }

    public async Task<NotificationPreferencesResponse> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        var preferences = await _dbContext.NotificationPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.UserId == userId,
                cancellationToken);

        return MapPreferences(preferences);
    }

    public async Task<NotificationPreferencesResponse> UpdatePreferencesAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ArgumentNullException.ThrowIfNull(request);
        ValidateLanguage(request.PreferredLanguage);

        var preferences = await _dbContext.NotificationPreferences
            .FirstOrDefaultAsync(
                x => x.UserId == userId,
                cancellationToken);

        if (preferences is null)
        {
            preferences = new NotificationPreference
            {
                Id = Guid.NewGuid(),
                UserId = userId
            };

            _dbContext.NotificationPreferences.Add(preferences);
        }

        preferences.PreferredLanguage = request.PreferredLanguage;
        preferences.PushEnabled = request.PushEnabled;
        preferences.BookingNotificationsEnabled =
            request.BookingNotificationsEnabled;
        preferences.ReminderNotificationsEnabled =
            request.ReminderNotificationsEnabled;
        preferences.ReviewNotificationsEnabled =
            request.ReviewNotificationsEnabled;
        preferences.TeamNotificationsEnabled =
            request.TeamNotificationsEnabled;
        preferences.LeaveNotificationsEnabled =
            request.LeaveNotificationsEnabled;
        preferences.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_NotificationPreferences_UserId"
            })
        {
            throw new InvalidOperationException(
                "Preferințele au fost actualizate simultan. Reîncearcă.");
        }

        return MapPreferences(preferences);
    }

    public async Task<UserDeviceResponse> RegisterDeviceAsync(
        Guid userId,
        Guid sessionId,
        RegisterDeviceRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        if (sessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare este invalidă.");
        }

        ArgumentNullException.ThrowIfNull(request);

        var token = request.FcmToken?.Trim();

        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > 4096)
        {
            throw new ArgumentException(
                "Tokenul Firebase este invalid.");
        }

        if (request.Platform is not ("ios" or "android"))
        {
            throw new ArgumentException(
                "Platforma trebuie să fie ios sau android.");
        }

        ValidateLanguage(request.Language);

        if (request.RegistrationVersion <= 0)
        {
            throw new ArgumentException(
                "Versiunea înregistrării este invalidă.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await _dbContext.Users
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Users"
            WHERE "Id" = {userId}
            FOR UPDATE
            """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !user.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "Contul utilizatorului nu este eligibil.");
        }

        var nowUtc = DateTime.UtcNow;

        var sessionIsActive =
            await _dbContext.RefreshTokens
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.UserId == userId &&
                        x.SessionId == sessionId &&
                        x.RevokedAt == null &&
                        x.ExpiresAt > nowUtc,
                    cancellationToken);

        if (!sessionIsActive)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare a expirat " +
                "sau a fost revocată.");
        }

        var device = await _dbContext.UserDevices
            .FirstOrDefaultAsync(
                x => x.FcmToken == token,
                cancellationToken);

        if (device is not null &&
            device.UserId != userId)
        {
            throw new InvalidOperationException(
                "Dispozitivul este asociat altui cont.");
        }

        if (device is not null &&
            device.SessionId.HasValue &&
            device.SessionId != sessionId)
        {
            throw new InvalidOperationException(
                "Tokenul Firebase aparține altei sesiuni. " +
                "Este necesar un token nou.");
        }

        var latestVersion =
            await _dbContext.UserDevices
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    x.SessionId == sessionId)
                .MaxAsync(
                    x => (long?)x.RegistrationVersion,
                    cancellationToken)
            ?? 0L;

        if (request.RegistrationVersion < latestVersion)
        {
            throw new InvalidOperationException(
                "Înregistrarea dispozitivului este depășită.");
        }

        if (request.RegistrationVersion == latestVersion)
        {
            if (device is null ||
                device.SessionId != sessionId ||
                device.RegistrationVersion != latestVersion ||
                !device.IsActive ||
                device.Platform != request.Platform ||
                device.Language != request.Language)
            {
                throw new InvalidOperationException(
                    "Versiunea înregistrării a fost deja utilizată.");
            }

            await transaction.CommitAsync(
                cancellationToken);

            return new UserDeviceResponse
            {
                Id = device.Id,
                Platform = device.Platform,
                Language = device.Language,
                IsActive = device.IsActive,
                CreatedAt = device.CreatedAt,
                LastSeenAt = device.LastSeenAt
            };
        }

        await _dbContext.UserDevices
            .Where(x =>
                x.UserId == userId &&
                x.SessionId == sessionId &&
                x.FcmToken != token &&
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

        if (device is null)
        {
            device = new UserDevice
            {
                Id = Guid.NewGuid(),

                UserId = userId,

                SessionId = sessionId,

                RegistrationVersion = request.RegistrationVersion,

                FcmToken = token,

                Platform = request.Platform,

                Language = request.Language,

                IsActive = true,

                CreatedAt = nowUtc,

                UpdatedAt = nowUtc,

                LastSeenAt = nowUtc
            };

            _dbContext.UserDevices.Add(device);
        }
        else
        {
            device.SessionId = sessionId;
            device.RegistrationVersion = request.RegistrationVersion;
            device.Platform = request.Platform;
            device.Language = request.Language;
            device.IsActive = true;
            device.UpdatedAt = nowUtc;
            device.LastSeenAt = nowUtc;
        }

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            } postgresException &&
            postgresException.ConstraintName is
                "IX_UserDevices_FcmToken" or
                "IX_UserDevices_SessionId")
        {
            throw new InvalidOperationException(
                "Dispozitivul a fost actualizat simultan. " +
                "Reîncearcă.");
        }

        return new UserDeviceResponse
        {
            Id = device.Id,

            Platform = device.Platform,

            Language = device.Language,

            IsActive = device.IsActive,

            CreatedAt = device.CreatedAt,

            LastSeenAt = device.LastSeenAt
        };
    }

    public async Task UnregisterDeviceAsync(
        Guid userId,
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateId(deviceId, "Dispozitivul");

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await _dbContext.Users
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Users"
            WHERE "Id" = {userId}
            FOR UPDATE
            """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !user.EmailConfirmed)
        {
            throw new UnauthorizedAccessException(
                "Contul utilizatorului nu este eligibil.");
        }

        var device = await _dbContext.UserDevices
            .SingleOrDefaultAsync(
                x =>
                    x.Id == deviceId &&
                    x.UserId == userId,
                cancellationToken);

        if (device is null)
        {
            throw new KeyNotFoundException(
                "Dispozitivul nu a fost găsit.");
        }

        if (device.IsActive)
        {
            device.IsActive = false;
            device.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        await transaction.CommitAsync(
            cancellationToken);
    }

    private static NotificationPreferencesResponse MapPreferences(
        NotificationPreference? preferences)
    {
        if (preferences is null)
        {
            return new NotificationPreferencesResponse
            {
                PreferredLanguage = "ro",
                PushEnabled = true,
                BookingNotificationsEnabled = true,
                ReminderNotificationsEnabled = true,
                ReviewNotificationsEnabled = true,
                TeamNotificationsEnabled = true,
                LeaveNotificationsEnabled = true
            };
        }

        return new NotificationPreferencesResponse
        {
            PreferredLanguage = preferences.PreferredLanguage,
            PushEnabled = preferences.PushEnabled,
            BookingNotificationsEnabled =
                preferences.BookingNotificationsEnabled,
            ReminderNotificationsEnabled =
                preferences.ReminderNotificationsEnabled,
            ReviewNotificationsEnabled =
                preferences.ReviewNotificationsEnabled,
            TeamNotificationsEnabled =
                preferences.TeamNotificationsEnabled,
            LeaveNotificationsEnabled =
                preferences.LeaveNotificationsEnabled
        };
    }

    private static void ValidateUserId(Guid userId)
    {
        ValidateId(userId, "Utilizatorul");
    }

    private static void ValidateId(Guid id, string name)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                $"{name} are un identificator invalid.");
    }

    private static void ValidateLanguage(string? language)
    {
        if (language is not ("ro" or "en" or "hu"))
            throw new ArgumentException(
                "Limba trebuie să fie ro, en sau hu.");
    }

    /// <summary>
    /// Informează dispozitivele conectate că lista
    /// notificărilor și numărul celor necitite
    /// trebuie actualizate.
    /// </summary>
    private async Task NotifyUnreadCountChangedAsync(
        Guid userId)
    {
        try
        {
            await _realtimeSender.SendUnreadCountChangedAsync(
                userId,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Evenimentul SignalR pentru utilizatorul {UserId} " +
                "nu a putut fi transmis.",
                userId);
        }
    }
}
