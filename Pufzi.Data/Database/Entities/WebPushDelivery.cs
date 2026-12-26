using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public sealed class WebPushDelivery
{
    public Guid Id { get; set; }

    public Guid NotificationId { get; set; }

    public Guid WebPushSubscriptionId { get; set; }

    public long SubscriptionRegistrationVersion { get; set; }

    public NotificationDeliveryStatus Status { get; set; }
        = NotificationDeliveryStatus.Pending;

    public int AttemptCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime AvailableAt { get; set; }

    public DateTime? LastAttemptAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public int? LastHttpStatusCode { get; set; }

    public string? LastError { get; set; }

    public Guid? LockId { get; set; }

    public DateTime? LockedUntil { get; set; }

    public Notification Notification { get; set; } = null!;

    public WebPushSubscription WebPushSubscription
    {
        get;
        set;
    } = null!;
}