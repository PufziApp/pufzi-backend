namespace Pufzi.Contracts.Messaging.Responses.Realtime;

/// <summary>
/// Informează clientul că accesul la o conversație
/// a fost revocat.
/// </summary>
public sealed class ChatAccessRevokedEventResponse
{
    /// <summary>
    /// Identificatorul unic al evenimentului persistent.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Identificatorul conversației pentru care
    /// accesul a fost revocat.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul participantului afectat.
    /// </summary>
    public Guid ParticipantId { get; set; }

    /// <summary>
    /// Identificatorul apartenenței la echipa salonului,
    /// dacă participantul este un angajat.
    /// </summary>
    public Guid? BusinessMembershipId { get; set; }

    /// <summary>
    /// Data și ora revocării accesului, în UTC.
    /// </summary>
    public DateTime RevokedAt { get; set; }
}