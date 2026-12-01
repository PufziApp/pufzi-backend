using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.BusinessReviews;

public partial class BusinessReviewService
{
    /// <summary>
    /// Publică o notificare către personalul autorizat
    /// al salonului atunci când este adăugată o recenzie.
    /// </summary>
    private async Task PublishReviewCreatedNotificationAsync(
        BusinessReview review,
        CancellationToken cancellationToken)
    {
        var recipientIds = await _dbContext.BusinessMemberships
            .AsNoTracking()
            .Where(x =>
                x.BusinessId == review.BusinessId &&
                x.IsActive &&
                x.RemovedAt == null &&
                x.User.IsActive &&
                x.UserId != review.UserId &&
                (
                    x.Role == BusinessRole.Owner ||
                    x.Role == BusinessRole.Receptionist
                ))
            .Select(x => x.UserId)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        if (recipientIds.Count == 0)
        {
            return;
        }

        var businessName = await _dbContext.Businesses
            .AsNoTracking()
            .Where(x => x.Id == review.BusinessId)
            .Select(x => x.Name)
            .SingleAsync(cancellationToken);

        var data = new Dictionary<string, string>
        {
            ["businessName"] = businessName
        };

        foreach (var recipientId in recipientIds)
        {
            await _notificationPublisher.PublishAsync(
                new NotificationPublishRequest
                {
                    UserId = recipientId,

                    Type = NotificationType.ReviewCreated,

                    IdempotencyKey =
                        $"review:{review.Id}:created",

                    BusinessId = review.BusinessId,

                    BookingId = review.BookingId,

                    Data = data
                },
                cancellationToken);
        }
    }

    /// <summary>
    /// Publică o notificare către client atunci când
    /// salonul adaugă un răspuns la recenzia acestuia.
    /// </summary>
    private async Task PublishReviewRepliedNotificationAsync(
        BusinessReview review,
        CancellationToken cancellationToken)
    {
        var businessName = await _dbContext.Businesses
            .AsNoTracking()
            .Where(x => x.Id == review.BusinessId)
            .Select(x => x.Name)
            .SingleAsync(cancellationToken);

        await _notificationPublisher.PublishAsync(
            new NotificationPublishRequest
            {
                UserId = review.UserId,

                Type = NotificationType.ReviewReplied,

                IdempotencyKey =
                    $"review:{review.Id}:replied:{review.RepliedAt!.Value.Ticks}",

                BusinessId = review.BusinessId,

                BookingId = review.BookingId,

                Data = new Dictionary<string, string>
                {
                    ["businessName"] = businessName
                }
            },
            cancellationToken);
    }
}