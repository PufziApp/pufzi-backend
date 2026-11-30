namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește operațiile pentru procesarea
/// notificărilor aflate în Transactional Outbox.
/// </summary>
public interface INotificationOutboxProcessor
{
    /// <summary>
    /// Procesează un lot de notificări disponibile
    /// pentru livrare.
    /// </summary>
    /// <returns>
    /// Numărul mesajelor preluate pentru procesare.
    /// </returns>
    Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default);
}