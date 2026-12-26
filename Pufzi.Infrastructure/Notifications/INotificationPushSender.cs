namespace Pufzi.Infrastructure.Notifications;

/// <summary>
/// Definește operațiile pentru trimiterea
/// notificărilor push către dispozitive.
/// </summary>
public interface INotificationPushSender
{
    /// <summary>
    /// Trimite o notificare push către
    /// dispozitivul specificat.
    /// </summary>
    Task<NotificationPushResult> SendAsync(
        NotificationPushRequest request,
        CancellationToken cancellationToken = default);
}