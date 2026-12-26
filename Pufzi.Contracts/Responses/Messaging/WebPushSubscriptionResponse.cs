namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile publice despre
/// un abonament Web Push al utilizatorului.
/// </summary>
public class WebPushSubscriptionResponse
{
    /// <summary>
    /// Identificatorul unic al abonamentului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Limba utilizată pentru notificările Web Push.
    /// </summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>
    /// Informațiile despre browserul și dispozitivul
    /// utilizat la înregistrarea abonamentului.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Indică dacă abonamentul este activ.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Indică dacă abonamentul aparține
    /// sesiunii autentificate curente.
    /// </summary>
    public bool IsCurrentSession { get; set; }

    /// <summary>
    /// Versiunea curentă a înregistrării abonamentului.
    /// </summary>
    public long RegistrationVersion { get; set; }

    /// <summary>
    /// Data și ora UTC la care abonamentul a fost creat.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care abonamentul
    /// a fost actualizat ultima dată.
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei înregistrări
    /// sau reconfirmări a abonamentului.
    /// </summary>
    public DateTime? LastSeenAt { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei notificări
    /// acceptate de serviciul Web Push.
    /// </summary>
    public DateTime? LastSuccessfulPushAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care abonamentul expiră,
    /// dacă această informație este disponibilă.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care abonamentul
    /// a fost dezactivat.
    /// </summary>
    public DateTime? DeactivatedAt { get; set; }
}