using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Verifică dacă reminderele pentru rezervări
/// mai sunt valabile înainte de livrare.
/// </summary>
internal static class NotificationReminderValidator
{
    private static readonly TimeSpan
        Reminder24HoursTolerance =
            TimeSpan.FromMinutes(30);

    private static readonly TimeSpan
        Reminder2HoursTolerance =
            TimeSpan.FromMinutes(15);

    public static async Task<bool> IsValidAsync(
        PufziDbContext dbContext,
        Notification notification,
        CancellationToken cancellationToken = default)
    {
        if (notification.Type !=
                NotificationType.BookingReminder24Hours &&
            notification.Type !=
                NotificationType.BookingReminder2Hours)
        {
            return true;
        }

        if (!notification.BookingId.HasValue)
        {
            return false;
        }

        if (!TryGetStartAtUtc(
                notification.DataJson,
                out var originalStartAtUtc))
        {
            return false;
        }

        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Where(x =>
                x.Id == notification.BookingId.Value &&
                x.UserId == notification.UserId &&
                x.BusinessId == notification.BusinessId &&
                x.Status == BookingStatus.Confirmed &&
                x.User.IsActive &&
                x.Appointments.Any())
            .Select(x => new
            {
                StartAt = x.Appointments.Min(
                    appointment => appointment.StartAt)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (booking is null)
        {
            return false;
        }

        if (booking.StartAt != originalStartAtUtc)
        {
            return false;
        }

        var nowUtc = DateTime.UtcNow;

        if (booking.StartAt <= nowUtc)
        {
            return false;
        }

        var reminderOffset =
            notification.Type ==
                NotificationType.BookingReminder24Hours
                    ? TimeSpan.FromHours(24)
                    : TimeSpan.FromHours(2);

        var tolerance =
            notification.Type ==
                NotificationType.BookingReminder24Hours
                    ? Reminder24HoursTolerance
                    : Reminder2HoursTolerance;

        var reminderAtUtc =
            booking.StartAt.Subtract(reminderOffset);

        if (reminderAtUtc > nowUtc)
        {
            return false;
        }

        if (nowUtc >= reminderAtUtc.Add(tolerance))
        {
            return false;
        }

        return true;
    }

    private static bool TryGetStartAtUtc(
        string? dataJson,
        out DateTime startAtUtc)
    {
        startAtUtc = default;

        if (string.IsNullOrWhiteSpace(dataJson))
        {
            return false;
        }

        try
        {
            using var document =
                JsonDocument.Parse(dataJson);

            if (document.RootElement.ValueKind !=
                JsonValueKind.Object)
            {
                return false;
            }

            if (!document.RootElement.TryGetProperty(
                    "startAtUtc",
                    out var startAtProperty))
            {
                return false;
            }

            if (startAtProperty.ValueKind !=
                JsonValueKind.String)
            {
                return false;
            }

            var value = startAtProperty.GetString();

            if (!DateTime.TryParseExact(
                    value,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var parsedDateTime))
            {
                return false;
            }

            if (parsedDateTime.Kind != DateTimeKind.Utc)
            {
                return false;
            }

            startAtUtc = parsedDateTime;

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}