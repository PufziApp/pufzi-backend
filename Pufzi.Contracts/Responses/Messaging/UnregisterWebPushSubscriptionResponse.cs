namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul operațiunii de dezactivare
/// a unui abonament Web Push.
/// </summary>
public class UnregisterWebPushSubscriptionResponse
{
    /// <summary>
    /// Identificatorul unic al abonamentului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Indică dacă abonamentul a fost dezactivat
    /// în cadrul operațiunii curente.
    /// </summary>
    public bool WasDeactivated { get; set; }

    /// <summary>
    /// Indică dacă abonamentul este activ
    /// după finalizarea operațiunii.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Data și ora UTC la care abonamentul
    /// a fost dezactivat.
    /// </summary>
    public DateTime? DeactivatedAt { get; set; }
}