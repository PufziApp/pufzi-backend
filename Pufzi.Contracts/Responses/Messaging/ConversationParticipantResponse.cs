namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile unui participant
/// la o conversație.
/// </summary>
public class ConversationParticipantResponse
{
    /// <summary>
    /// Identificatorul unic al participantului.
    /// </summary>
    public Guid Id { get; set; }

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
    /// Rolul participantului în cadrul business-ului,
    /// dacă acesta este membru al echipei.
    /// </summary>
    public string? BusinessRole { get; set; }

    /// <summary>
    /// Indică dacă participantul este activ
    /// în cadrul conversației.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Data și ora UTC la care participantul
    /// s-a alăturat conversației.
    /// </summary>
    public DateTime JoinedAt { get; set; }
}