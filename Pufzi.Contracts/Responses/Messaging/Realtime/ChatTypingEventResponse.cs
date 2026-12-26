namespace Pufzi.Contracts.Messaging.Responses.Realtime;

/// <summary>
/// Reprezintă modificarea stării de tastare
/// a unui participant într-o conversație.
/// </summary>
public sealed class ChatTypingEventResponse
{
    /// <summary>
    /// Identificatorul conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul participantului care tastează.
    /// </summary>
    public Guid ParticipantId { get; set; }

    /// <summary>
    /// Momentul intrării participantului în conversație.
    /// </summary>
    public DateTime ParticipantJoinedAt { get; set; }

    /// <summary>
    /// Revizia stării de tastare în instanța API.
    /// </summary>
    public long Revision { get; set; }

    /// <summary>
    /// Momentul expirării stării de tastare.
    /// Este null atunci când tastarea s-a oprit.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }
}