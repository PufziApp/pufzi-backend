namespace Pufzi.Infrastructure.Notifications;

public enum WebPushSendStatus
{
    Sent = 1,

    InvalidSubscription = 2,

    TemporaryFailure = 3,

    PermanentFailure = 4,

    Disabled = 5,

    Expired = 6
}