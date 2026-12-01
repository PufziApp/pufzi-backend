using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.Leave;

public partial class LeaveService
{
    /// <summary>
    /// Publică o notificare către proprietarii salonului
    /// atunci când un angajat solicită concediu.
    /// </summary>
    private async Task PublishLeaveRequestedNotificationAsync(
        LeaveRequest leaveRequest,
        BusinessMembership membership,
        CancellationToken cancellationToken)
    {
        var recipientIds =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Where(x =>
                    x.BusinessId == membership.BusinessId &&
                    x.Role == BusinessRole.Owner &&
                    x.IsActive &&
                    x.RemovedAt == null &&
                    x.User.IsActive &&
                    x.UserId != membership.UserId)
                .Select(x => x.UserId)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

        if (recipientIds.Count == 0)
        {
            return;
        }

        var employeeName =
            $"{membership.User.FirstName} " +
            $"{membership.User.LastName}";

        var data = new Dictionary<string, string>
        {
            ["employeeName"] = employeeName.Trim(),

            ["leaveRequestId"] =
                leaveRequest.Id.ToString(),

            ["startDate"] =
                leaveRequest.StartDate.ToString("yyyy-MM-dd"),

            ["endDate"] =
                leaveRequest.EndDate.ToString("yyyy-MM-dd")
        };

        foreach (var recipientId in recipientIds)
        {
            await _notificationPublisher.PublishAsync(
                new NotificationPublishRequest
                {
                    UserId = recipientId,

                    Type = NotificationType.LeaveRequested,

                    IdempotencyKey =
                        $"leave:{leaveRequest.Id}:requested",

                    BusinessId = membership.BusinessId,

                    Data = data
                },
                cancellationToken);
        }
    }

    /// <summary>
    /// Publică o notificare către angajat atunci când
    /// cererea sa de concediu este aprobată,
    /// respinsă sau revocată.
    /// </summary>
    private async Task PublishLeaveReviewedNotificationAsync(
        LeaveRequest leaveRequest,
        Guid performedByUserId,
        NotificationType type,
        string eventKey,
        CancellationToken cancellationToken)
    {
        var membership =
            leaveRequest.BusinessMembership;

        if (membership.UserId == performedByUserId ||
            !membership.User.IsActive)
        {
            return;
        }

        await _notificationPublisher.PublishAsync(
            new NotificationPublishRequest
            {
                UserId = membership.UserId,

                Type = type,

                IdempotencyKey =
                    $"leave:{leaveRequest.Id}:{eventKey}",

                BusinessId = membership.BusinessId,

                Data = new Dictionary<string, string>
                {
                    ["leaveRequestId"] =
                        leaveRequest.Id.ToString(),

                    ["startDate"] =
                        leaveRequest.StartDate.ToString("yyyy-MM-dd"),

                    ["endDate"] =
                        leaveRequest.EndDate.ToString("yyyy-MM-dd")
                }
            },
            cancellationToken);
    }
}