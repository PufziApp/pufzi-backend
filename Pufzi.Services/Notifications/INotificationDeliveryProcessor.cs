namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește operațiile pentru procesarea
/// livrărilor individuale de notificări push.
/// </summary>
public interface INotificationDeliveryProcessor
{
    /// <summary>
    /// Procesează un lot de livrări disponibile.
    /// </summary>
    /// <returns>
    /// Numărul livrărilor preluate pentru procesare.
    /// </returns>
    Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default);
}