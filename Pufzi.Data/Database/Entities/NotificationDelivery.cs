using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

/// <summary>
/// Reprezintă livrarea individuală a unei
/// notificări push către un dispozitiv.
/// </summary>
public sealed class NotificationDelivery
{
    public Guid Id { get; set; }

    public Guid NotificationId { get; set; }

    public Guid UserDeviceId { get; set; }

    public NotificationDeliveryStatus Status { get; set; }
        = NotificationDeliveryStatus.Pending;

    public int AttemptCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime AvailableAt { get; set; }

    public DateTime? LastAttemptAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public string? ProviderMessageId { get; set; }

    public string? LastError { get; set; }

    public Guid? LockId { get; set; }

    public DateTime? LockedUntil { get; set; }

    public Notification Notification { get; set; } = null!;

    public UserDevice UserDevice { get; set; } = null!;
}