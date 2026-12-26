namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile detaliate ale unei conversații,
/// inclusiv participanții și informațiile de contact disponibile.
/// </summary>
public class ConversationDetailsResponse : ConversationResponse
{
    /// <summary>
    /// Numele business-ului căruia
    /// îi aparține conversația.
    /// </summary>
    public string BusinessName { get; set; } = string.Empty;

    /// <summary>
    /// Numărul public de telefon al business-ului,
    /// dacă acesta este disponibil.
    /// </summary>
    public string? BusinessPhoneNumber { get; set; }

    /// <summary>
    /// Indică dacă participantul curent poate utiliza
    /// opțiunea de apelare telefonică a business-ului.
    /// </summary>
    public bool CanCallBusiness { get; set; }

    /// <summary>
    /// Lista participanților activi și vizibili
    /// pentru participantul curent.
    /// </summary>
    public IReadOnlyList<ConversationParticipantResponse> Participants { get; set; } = Array.Empty<ConversationParticipantResponse>();
}