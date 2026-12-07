namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă starea citirii unei conversații
/// pentru participantul curent.
/// </summary>
public class ConversationReadStateResponse
{
    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul unic al participantului curent.
    /// </summary>
    public Guid ParticipantId { get; set; }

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
    /// Prima secvență a unui mesaj necitit,
    /// dacă există mesaje necitite.
    /// </summary>
    public long? FirstUnreadSequence { get; set; }

    /// <summary>
    /// Numărul mesajelor necitite
    /// de participantul curent.
    /// </summary>
    public int UnreadCount { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei actualizări
    /// efective a secvenței citite.
    /// </summary>
    public DateTime? LastReadAt { get; set; }
}