namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește operațiile pentru publicarea
/// notificărilor și pregătirea mesajelor Outbox.
/// </summary>
public interface INotificationPublisher
{
    /// <summary>
    /// Rezervă cheia evenimentului și pregătește
    /// notificarea și mesajul Outbox în cadrul
    /// tranzacției active.
    /// </summary>
    /// <remarks>
    /// Apelantul trebuie să utilizeze același DbContext,
    /// să salveze modificările și să confirme tranzacția.
    /// </remarks>
    /// <returns>
    /// Identificatorul notificării asociate evenimentului,
    /// inclusiv dacă notificarea a fost ștearsă ulterior.
    /// </returns>
    Task<Guid> PublishAsync(
        NotificationPublishRequest request,
        CancellationToken cancellationToken = default);
}