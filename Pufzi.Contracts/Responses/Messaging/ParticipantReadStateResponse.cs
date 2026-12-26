namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre starea citirii
/// mesajelor de către un participant la conversație.
/// </summary>
public class ParticipantReadStateResponse
{
    /// <summary>
    /// Identificatorul unic al participantului.
    /// </summary>
    public Guid ParticipantId { get; set; }

    /// <summary>
    /// Identificatorul unic al utilizatorului.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Tipul participantului la conversație.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Identificatorul apartenenței la business,
    /// dacă participantul este membru al acestuia.
    /// </summary>
    public Guid? BusinessMembershipId { get; set; }

    /// <summary>
    /// Numele afișat al participantului.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Adresa imaginii de profil a participantului,
    /// dacă aceasta este disponibilă.
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// Prima secvență a mesajelor vizibile
    /// pentru participant.
    /// </summary>
    public long VisibleFromSequence { get; set; }

    /// <summary>
    /// Ultima secvență citită de participant.
    /// </summary>
    public long LastReadSequence { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei actualizări
    /// efective a secvenței citite.
    /// </summary>
    public DateTime? LastReadAt { get; set; }
}