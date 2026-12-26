namespace Pufzi.Infrastructure.Notifications;

public sealed class WebPushSendRequest
{
    public required Guid NotificationId { get; init; }

    public required string Endpoint { get; init; }

    public required string P256dh { get; init; }

    public required string Auth { get; init; }

    public required string Type { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public Guid? BusinessId { get; init; }

    public Guid? BookingId { get; init; }

    public Guid? ConversationId { get; init; }

    public Guid? ChatMessageId { get; init; }
}