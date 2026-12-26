namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre confirmările
/// de citire disponibile într-o conversație.
/// </summary>
public class ConversationReadReceiptsResponse
{
    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Lista stărilor de citire ale participanților
    /// care pot fi afișați participantului curent.
    /// </summary>
    public IReadOnlyList<ParticipantReadStateResponse> Participants { get; set; } = Array.Empty<ParticipantReadStateResponse>();

    /// <summary>
    /// Ultima secvență citită de client,
    /// dacă această informație este disponibilă.
    /// </summary>
    public long? CustomerLastReadSequence { get; set; }

    /// <summary>
    /// Ultima secvență citită de cel puțin
    /// un membru activ al business-ului,
    /// dacă această informație este disponibilă.
    /// </summary>
    public long? BusinessLastReadSequence { get; set; }
}