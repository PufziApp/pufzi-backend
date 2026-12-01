namespace Pufzi.Infrastructure.Notifications;

/// <summary>
/// Reprezintă rezultatul unei încercări
/// de trimitere a unei notificări push.
/// </summary>
public enum NotificationPushStatus
{
    Sent = 1,

    InvalidToken = 2,

    TemporaryFailure = 3,

    PermanentFailure = 4,

    Disabled = 5
}