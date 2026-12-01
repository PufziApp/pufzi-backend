using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Pregătește notificările și mesajele Outbox,
/// asigurând deduplicarea persistentă a evenimentelor.
/// </summary>
public sealed class NotificationPublisher
    : INotificationPublisher
{
    private const int MaxIdempotencyKeyLength = 250;

    private const int MaxDataSizeBytes = 16 * 1024;

    private readonly PufziDbContext _dbContext;

    public NotificationPublisher(
        PufziDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Guid> PublishAsync(
        NotificationPublishRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var idempotencyKey =
            request.IdempotencyKey.Trim();

        var dataJson =
            JsonSerializer.Serialize(request.Data);

        if (Encoding.UTF8.GetByteCount(dataJson) >
            MaxDataSizeBytes)
        {
            throw new ArgumentException(
                "Datele notificării depășesc " +
                "dimensiunea maximă permisă.");
        }

        // Verificăm dacă există o tranzacție activă.
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Publicarea notificărilor necesită " +
                "o tranzacție activă.");
        }

        // Verificăm evenimentele deja urmărite
        // de contextul EF Core.
        var localEvent =
            _dbContext.NotificationEvents.Local
                .FirstOrDefault(x =>
                    x.UserId == request.UserId &&
                    x.IdempotencyKey == idempotencyKey);

        if (localEvent is not null)
        {
            return localEvent.NotificationId;
        }

        var nowUtc = DateTime.UtcNow;

        var eventId = Guid.NewGuid();

        var notificationId = Guid.NewGuid();

        // Rezervăm atomic cheia evenimentului.
        // PostgreSQL gestionează conflictele concurente.
        var insertedRows =
            await _dbContext.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO "NotificationEvents"
                    (
                        "Id",
                        "UserId",
                        "NotificationId",
                        "IdempotencyKey",
                        "CreatedAt"
                    )
                    VALUES
                    (
                        {eventId},
                        {request.UserId},
                        {notificationId},
                        {idempotencyKey},
                        {nowUtc}
                    )
                    ON CONFLICT
                    (
                        "UserId",
                        "IdempotencyKey"
                    )
                    DO NOTHING
                    """,
                    cancellationToken);

        // Evenimentul a fost deja publicat.
        if (insertedRows == 0)
        {
            return await _dbContext.NotificationEvents
                .AsNoTracking()
                .Where(x =>
                    x.UserId == request.UserId &&
                    x.IdempotencyKey == idempotencyKey)
                .Select(x => x.NotificationId)
                .SingleAsync(cancellationToken);
        }

        var notification = new Notification
        {
            Id = notificationId,

            UserId = request.UserId,

            Type = request.Type,

            IdempotencyKey = idempotencyKey,

            DataJson = dataJson,

            BusinessId = request.BusinessId,

            BookingId = request.BookingId,

            IsRead = false,

            ReadAt = null,

            CreatedAt = nowUtc
        };

        var outbox = new NotificationOutbox
        {
            Id = Guid.NewGuid(),

            NotificationId = notification.Id,

            Notification = notification,

            CreatedAt = nowUtc,

            AvailableAt = nowUtc,

            ProcessedAt = null,

            SignalRProcessedAt = null,

            FailedAt = null,

            LockId = null,

            LockedUntil = null,

            AttemptCount = 0,

            LastError = null
        };

        _dbContext.Notifications.Add(notification);

        _dbContext.NotificationOutbox.Add(outbox);

        return notification.Id;
    }

    private static void ValidateRequest(
        NotificationPublishRequest request)
    {
        if (request.UserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul utilizatorului este invalid.",
                nameof(request.UserId));
        }

        if (!Enum.IsDefined(request.Type))
        {
            throw new ArgumentException(
                "Tipul notificării este invalid.",
                nameof(request.Type));
        }

        if (string.IsNullOrWhiteSpace(
                request.IdempotencyKey))
        {
            throw new ArgumentException(
                "Cheia de idempotency este obligatorie.",
                nameof(request.IdempotencyKey));
        }

        if (request.IdempotencyKey.Trim().Length >
            MaxIdempotencyKeyLength)
        {
            throw new ArgumentException(
                "Cheia de idempotency depășește " +
                "lungimea maximă permisă.",
                nameof(request.IdempotencyKey));
        }

        if (request.BusinessId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul salonului este invalid.",
                nameof(request.BusinessId));
        }

        if (request.BookingId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul programării este invalid.",
                nameof(request.BookingId));
        }

        ArgumentNullException.ThrowIfNull(request.Data);
    }
}