namespace Pufzi.Api.Hubs;

/// <summary>
/// Definește evenimentele trimise către
/// clienții conectați prin SignalR.
/// </summary>
public interface INotificationHubClient
{
    /// <summary>
    /// Informează clientul că a primit
    /// o notificare nouă.
    /// </summary>
    Task NotificationReceived(Guid notificationId);

    /// <summary>
    /// Informează clientul că trebuie să
    /// actualizeze numărul notificărilor necitite.
    /// </summary>
    Task UnreadCountChanged();
}