using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Conține informațiile necesare pentru
/// publicarea unei notificări.
/// </summary>
public sealed class NotificationPublishRequest
{
    /// <summary>
    /// Identificatorul utilizatorului destinatar.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Tipul notificării.
    /// </summary>
    public required NotificationType Type { get; init; }

    /// <summary>
    /// Cheia unică a evenimentului, utilizată
    /// pentru prevenirea notificărilor duplicate.
    /// </summary>
    public required string IdempotencyKey { get; init; }

    /// <summary>
    /// Identificatorul salonului asociat notificării.
    /// </summary>
    public Guid? BusinessId { get; init; }

    /// <summary>
    /// Identificatorul programării asociate notificării.
    /// </summary>
    public Guid? BookingId { get; init; }

    /// <summary>
    /// Datele utilizate pentru generarea
    /// mesajului în limba utilizatorului.
    /// </summary>
    public IReadOnlyDictionary<string, string> Data
    { get; init; } =
            new Dictionary<string, string>();
}