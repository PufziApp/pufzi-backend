using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.Bookings.Reminders;

public sealed class BookingReminderService
    : IBookingReminderService
{
    private const int BatchSize = 100;

    private readonly PufziDbContext _dbContext;
    private readonly INotificationPublisher _notificationPublisher;

    public BookingReminderService(
        PufziDbContext dbContext,
        INotificationPublisher notificationPublisher)
    {
        _dbContext = dbContext;
        _notificationPublisher = notificationPublisher;
    }

    public async Task<int> ProcessRemindersAsync(
        CancellationToken cancellationToken = default)
    {
        var processed24Hours =
            await ProcessReminderTypeAsync(
                NotificationType.BookingReminder24Hours,
                TimeSpan.FromHours(24),
                TimeSpan.FromMinutes(30),
                cancellationToken);

        var processed2Hours =
            await ProcessReminderTypeAsync(
                NotificationType.BookingReminder2Hours,
                TimeSpan.FromHours(2),
                TimeSpan.FromMinutes(15),
                cancellationToken);

        return processed24Hours + processed2Hours;
    }

    private async Task<int> ProcessReminderTypeAsync(
        NotificationType notificationType,
        TimeSpan reminderOffset,
        TimeSpan tolerance,
        CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;

        var windowEnd =
            nowUtc.Add(reminderOffset);

        var windowStart =
            windowEnd.Subtract(tolerance);

        var candidates = await _dbContext.Bookings
            .AsNoTracking()
            .Where(x =>
                x.Status == BookingStatus.Confirmed &&
                x.User.IsActive &&
                x.Appointments.Any())
            .Select(x => new
            {
                x.Id,
                StartAt = x.Appointments.Min(
                    appointment => appointment.StartAt)
            })
            .Where(x =>
                x.StartAt > windowStart &&
                x.StartAt <= windowEnd)
            .OrderBy(x => x.StartAt)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var processedCount = 0;

        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (processedCount >= BatchSize)
            {
                break;
            }

            var published = await ProcessBookingAsync(
                candidate.Id,
                notificationType,
                reminderOffset,
                tolerance,
                cancellationToken);

            if (published)
            {
                processedCount++;
            }
        }

        return processedCount;
    }

    private async Task<bool> ProcessBookingAsync(
        Guid bookingId,
        NotificationType notificationType,
        TimeSpan reminderOffset,
        TimeSpan tolerance,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        try
        {
            var booking = await _dbContext.Bookings
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "Bookings"
                    WHERE "Id" = {bookingId}
                    FOR UPDATE
                    """)
                .SingleOrDefaultAsync(cancellationToken);

            if (booking is null ||
                booking.Status != BookingStatus.Confirmed)
            {
                return false;
            }

            var userIsActive = await _dbContext.Users
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.Id == booking.UserId &&
                        x.IsActive,
                    cancellationToken);

            if (!userIsActive)
            {
                return false;
            }

            var appointments =
                await _dbContext.Appointments
                    .AsNoTracking()
                    .Where(x => x.BookingId == booking.Id)
                    .OrderBy(x => x.StartAt)
                    .ThenBy(x => x.SortOrder)
                    .Select(x => new
                    {
                        x.StartAt,
                        PetName = x.Pet.Name
                    })
                    .ToListAsync(cancellationToken);

            if (appointments.Count == 0)
            {
                return false;
            }

            var startAtUtc =
                appointments[0].StartAt;

            var nowUtc =
                DateTime.UtcNow;

            var reminderAtUtc =
                startAtUtc.Subtract(reminderOffset);

            if (startAtUtc <= nowUtc ||
                reminderAtUtc > nowUtc ||
                reminderAtUtc <= nowUtc.Subtract(tolerance))
            {
                return false;
            }

            var idempotencyKey =
                $"booking:{booking.Id}:reminder:" +
                $"{(int)notificationType}:{startAtUtc.Ticks}";

            var alreadyPublished =
                await _dbContext.NotificationEvents
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.UserId == booking.UserId &&
                            x.IdempotencyKey == idempotencyKey,
                        cancellationToken);

            if (alreadyPublished)
            {
                return false;
            }

            var businessName =
                await _dbContext.Businesses
                    .AsNoTracking()
                    .Where(x => x.Id == booking.BusinessId)
                    .Select(x => x.Name)
                    .SingleAsync(cancellationToken);

            var petNames = string.Join(
                ", ",
                appointments
                    .Select(x => x.PetName)
                    .Distinct());

            await _notificationPublisher.PublishAsync(
                new NotificationPublishRequest
                {
                    UserId = booking.UserId,

                    Type = notificationType,

                    IdempotencyKey = idempotencyKey,

                    BusinessId = booking.BusinessId,

                    BookingId = booking.Id,

                    Data = new Dictionary<string, string>
                    {
                        ["businessName"] = businessName,

                        ["petName"] = petNames,

                        ["startAtUtc"] =
                            startAtUtc.ToString("O")
                    }
                },
                cancellationToken);

            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return true;
        }
        finally
        {
            _dbContext.ChangeTracker.Clear();
        }
    }
}