namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește operațiile pentru transmiterea
/// evenimentelor de notificare în timp real.
/// </summary>
public interface INotificationRealtimeSender
{
    Task SendNotificationReceivedAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task SendUnreadCountChangedAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}