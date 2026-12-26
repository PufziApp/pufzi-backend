namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre expeditorul
/// unui mesaj din cadrul unei conversații.
/// </summary>
public class MessageSenderResponse
{
    /// <summary>
    /// Identificatorul unic al utilizatorului
    /// care a trimis mesajul.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Tipul participantului care a trimis mesajul.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Identificatorul apartenenței la business
    /// a expeditorului, dacă este cazul.
    /// </summary>
    public Guid? BusinessMembershipId { get; set; }

    /// <summary>
    /// Numele afișat al expeditorului.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Adresa imaginii de profil afișate
    /// pentru expeditor, dacă este disponibilă.
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// Rolul expeditorului în cadrul business-ului,
    /// dacă acesta poate fi afișat participantului curent.
    /// </summary>
    public string? BusinessRole { get; set; }
}