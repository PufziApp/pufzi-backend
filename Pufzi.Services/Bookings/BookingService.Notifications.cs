using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.Bookings;

public partial class BookingService
{
    /// <summary>
    /// Pregătește datele necesare pentru localizarea
    /// notificărilor asociate unei rezervări.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, string>>
        GetBookingNotificationDataAsync(
            Booking booking,
            CancellationToken cancellationToken)
    {
        var businessName = await _dbContext.Businesses
            .AsNoTracking()
            .Where(x => x.Id == booking.BusinessId)
            .Select(x => x.Name)
            .SingleAsync(cancellationToken);

        var petNames = await _dbContext.Appointments
            .AsNoTracking()
            .Where(x => x.BookingId == booking.Id)
            .OrderBy(x => x.SortOrder)
            .Join(
                _dbContext.Pets.AsNoTracking(),
                appointment => appointment.PetId,
                pet => pet.Id,
                (appointment, pet) => pet.Name)
            .ToListAsync(cancellationToken);

        return new Dictionary<string, string>
        {
            ["businessName"] = businessName,

            ["petName"] = string.Join(", ", petNames)
        };
    }

    /// <summary>
    /// Publică o notificare către clientul
    /// care deține rezervarea.
    /// </summary>
    private async Task PublishCustomerNotificationAsync(
        Booking booking,
        NotificationType type,
        string eventKey,
        CancellationToken cancellationToken)
    {
        var data =
            await GetBookingNotificationDataAsync(
                booking,
                cancellationToken);

        await _notificationPublisher.PublishAsync(
            new NotificationPublishRequest
            {
                UserId = booking.UserId,

                Type = type,

                IdempotencyKey =
                    $"booking:{booking.Id}:{eventKey}",

                BusinessId = booking.BusinessId,

                BookingId = booking.Id,

                Data = data
            },
            cancellationToken);
    }

    /// <summary>
    /// Publică notificări către personalul salonului
    /// responsabil de rezervare.
    /// </summary>
    private async Task PublishSalonNotificationAsync(
        Booking booking,
        Guid performedByUserId,
        NotificationType type,
        string eventKey,
        CancellationToken cancellationToken)
    {
        var recipientIds =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Where(x =>
                    x.BusinessId == booking.BusinessId &&
                    x.IsActive &&
                    x.RemovedAt == null &&
                    x.User.IsActive &&
                    x.UserId != performedByUserId &&
                    (
                        x.Role == BusinessRole.Owner ||
                        x.Role == BusinessRole.Receptionist ||
                        (
                            x.Role == BusinessRole.Groomer &&
                            x.Id == booking.BusinessMembershipId
                        )
                    ))
                .Select(x => x.UserId)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

        if (recipientIds.Count == 0)
        {
            return;
        }

        var data =
            await GetBookingNotificationDataAsync(
                booking,
                cancellationToken);

        foreach (var recipientId in recipientIds)
        {
            await _notificationPublisher.PublishAsync(
                new NotificationPublishRequest
                {
                    UserId = recipientId,

                    Type = type,

                    IdempotencyKey =
                        $"booking:{booking.Id}:{eventKey}",

                    BusinessId = booking.BusinessId,

                    BookingId = booking.Id,

                    Data = data
                },
                cancellationToken);
        }
    }
}