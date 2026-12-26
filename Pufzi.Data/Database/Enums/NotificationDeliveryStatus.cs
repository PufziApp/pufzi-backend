namespace Pufzi.Data.Database.Enums;

/// <summary>
/// Reprezintă starea livrării unei notificări
/// push către un dispozitiv.
/// </summary>
public enum NotificationDeliveryStatus
{
    Pending = 1,

    Sent = 2,

    Failed = 3,

    Skipped = 4
}