namespace Pufzi.Contracts.Messaging.Responses.Realtime;

/// <summary>
/// Reprezintă un eveniment în timp real asociat
/// unui mesaj dintr-o conversație.
/// </summary>
public sealed class ChatMessageEventResponse
{
    /// <summary>
    /// Identificatorul unic al evenimentului persistent.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Identificatorul conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul mesajului afectat.
    /// </summary>
    public Guid MessageId { get; set; }

    /// <summary>
    /// Numărul secvențial al mesajului în conversație.
    /// </summary>
    public long Sequence { get; set; }

    /// <summary>
    /// Versiunea mesajului la momentul distribuirii
    /// evenimentului.
    /// </summary>
    public long Version { get; set; }

    /// <summary>
    /// Data și ora creării evenimentului, în UTC.
    /// </summary>
    public DateTime OccurredAt { get; set; }
}