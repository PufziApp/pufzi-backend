namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile generale ale unei conversații
/// pentru participantul curent.
/// </summary>
public class ConversationResponse
{
    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Tipul conversației.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Identificatorul unic al business-ului
    /// căruia îi aparține conversația.
    /// </summary>
    public Guid BusinessId { get; set; }

    /// <summary>
    /// Identificatorul clientului, dacă este
    /// o conversație între client și business.
    /// </summary>
    public Guid? CustomerUserId { get; set; }

    /// <summary>
    /// Identificatorul participantului curent.
    /// </summary>
    public Guid CurrentParticipantId { get; set; }

    /// <summary>
    /// Tipul participantului curent.
    /// </summary>
    public string CurrentParticipantType { get; set; } = string.Empty;

    /// <summary>
    /// Identificatorul apartenenței la business
    /// a participantului curent, dacă este cazul.
    /// </summary>
    public Guid? CurrentBusinessMembershipId { get; set; }

    /// <summary>
    /// Numele afișat al conversației
    /// pentru participantul curent.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Adresa imaginii afișate pentru conversație,
    /// dacă aceasta este disponibilă.
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// Numărul participanților activi
    /// din cadrul conversației.
    /// </summary>
    public int ParticipantCount { get; set; }

    /// <summary>
    /// Numărul mesajelor necitite
    /// de participantul curent.
    /// </summary>
    public int UnreadCount { get; set; }

    /// <summary>
    /// Indică dacă notificările conversației
    /// sunt dezactivate pentru participantul curent.
    /// </summary>
    public bool IsMuted { get; set; }

    /// <summary>
    /// Indică dacă conversația este arhivată
    /// pentru participantul curent.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// poate trimite mesaje în conversație.
    /// </summary>
    public bool CanSendMessages { get; set; }

    /// <summary>
    /// Prima secvență a mesajelor vizibile
    /// pentru participantul curent.
    /// </summary>
    public long VisibleFromSequence { get; set; }

    /// <summary>
    /// Ultima secvență citită
    /// de participantul curent.
    /// </summary>
    public long LastReadSequence { get; set; }

    /// <summary>
    /// Ultima secvență atribuită unui mesaj
    /// din cadrul conversației.
    /// </summary>
    public long LastMessageSequence { get; set; }

    /// <summary>
    /// Informațiile ultimului mesaj vizibil
    /// pentru participantul curent.
    /// </summary>
    public ConversationLastMessageResponse? LastMessage { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimului mesaj vizibil
    /// pentru participantul curent.
    /// </summary>
    public DateTime? LastMessageAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care conversația a fost creată.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei actualizări
    /// a conversației.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
}