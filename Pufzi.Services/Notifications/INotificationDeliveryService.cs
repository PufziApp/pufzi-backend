namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește operațiile pentru generarea
/// livrărilor individuale de notificări push.
/// </summary>
public interface INotificationDeliveryService
{
    /// <summary>
    /// Generează livrări pentru dispozitivele
    /// eligibile ale utilizatorului destinatar.
    /// </summary>
    /// <returns>
    /// Numărul livrărilor nou create.
    /// </returns>
    Task<int> CreateDeliveriesAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);
}