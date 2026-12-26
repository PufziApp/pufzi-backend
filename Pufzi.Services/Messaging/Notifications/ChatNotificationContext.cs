using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Notifications;

public sealed class ChatNotificationContext
{
    public required ChatNotificationPayload Payload
    {
        get;
        init;
    }

    public required Guid BusinessId
    {
        get;
        init;
    }

    public required Guid SenderUserId
    {
        get;
        init;
    }

    public required long MessageSequence
    {
        get;
        init;
    }

    public required ConversationType ConversationType
    {
        get;
        init;
    }
}