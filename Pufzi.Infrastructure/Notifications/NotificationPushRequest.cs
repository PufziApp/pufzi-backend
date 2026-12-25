namespace Pufzi.Infrastructure.Notifications;

/// <summary>
/// Conține informațiile necesare pentru trimiterea
/// unei notificări push către un dispozitiv.
/// </summary>
public sealed class NotificationPushRequest
{
    public required Guid NotificationId { get; init; }

    public required string FcmToken { get; init; }

    public required string Type { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public Guid? BusinessId { get; init; }

    public Guid? BookingId { get; init; }

    public Guid? ConversationId { get; init; }

    public Guid? ChatMessageId { get; init; }
}