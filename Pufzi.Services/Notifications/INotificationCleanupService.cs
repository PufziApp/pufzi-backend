namespace Pufzi.Services.Notifications;

/// <summary>
/// Gestionează curățarea periodică a înregistrărilor
/// tehnice vechi din modulul de notificări.
/// </summary>
public interface INotificationCleanupService
{
    Task<int> CleanupAsync(CancellationToken cancellationToken = default);
}