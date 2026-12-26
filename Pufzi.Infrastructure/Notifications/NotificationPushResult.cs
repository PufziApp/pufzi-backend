namespace Pufzi.Infrastructure.Notifications;

/// <summary>
/// Conține rezultatul trimiterii unei
/// notificări push către un dispozitiv.
/// </summary>
public sealed class NotificationPushResult
{
    public required NotificationPushStatus Status
    { get; init; }

    public string? ProviderMessageId { get; init; }

    public string? ErrorCode { get; init; }
}