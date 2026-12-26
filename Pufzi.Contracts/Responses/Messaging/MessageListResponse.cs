namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul încărcării paginate
/// a mesajelor din cadrul unei conversații.
/// </summary>
public class MessageListResponse
{
    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Lista mesajelor returnate,
    /// ordonate crescător după secvență.
    /// </summary>
    public IReadOnlyList<MessageResponse> Items { get; set; } =
        Array.Empty<MessageResponse>();

    /// <summary>
    /// Numărul maxim de mesaje solicitate.
    /// </summary>
    public int Limit { get; set; }

    /// <summary>
    /// Prima secvență din lista mesajelor returnate,
    /// dacă lista nu este goală.
    /// </summary>
    public long? FirstSequence { get; set; }

    /// <summary>
    /// Ultima secvență din lista mesajelor returnate,
    /// dacă lista nu este goală.
    /// </summary>
    public long? LastSequence { get; set; }

    /// <summary>
    /// Indică dacă există mesaje vizibile mai vechi
    /// decât cele returnate.
    /// </summary>
    public bool HasMoreBefore { get; set; }

    /// <summary>
    /// Indică dacă există mesaje vizibile mai noi
    /// decât cele returnate.
    /// </summary>
    public bool HasMoreAfter { get; set; }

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
    /// Numărul mesajelor necitite
    /// de participantul curent.
    /// </summary>
    public int UnreadCount { get; set; }
}