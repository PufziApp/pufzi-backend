namespace Pufzi.Contracts.Messaging.Responses.Realtime;

/// <summary>
/// Informează clientul că datele unei conversații
/// trebuie actualizate.
/// </summary>
public sealed class ChatConversationEventResponse
{
    /// <summary>
    /// Identificatorul unic al evenimentului persistent.
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Identificatorul conversației afectate.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Data și ora creării evenimentului, în UTC.
    /// </summary>
    public DateTime OccurredAt { get; set; }
}