namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul unei operațiuni
/// de actualizare a reacțiilor unui mesaj.
/// </summary>
public class MessageReactionUpdateResponse
{
    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul unic al mesajului.
    /// </summary>
    public Guid MessageId { get; set; }

    /// <summary>
    /// Indică dacă reacțiile mesajului
    /// au fost modificate efectiv.
    /// </summary>
    public bool WasUpdated { get; set; }

    /// <summary>
    /// Reacția curentă a participantului,
    /// dacă acesta are o reacție asociată mesajului.
    /// </summary>
    public string? CurrentReaction { get; set; }

    /// <summary>
    /// Lista actualizată a reacțiilor mesajului,
    /// grupate după caracterul sau secvența emoji.
    /// </summary>
    public IReadOnlyList<MessageReactionSummaryResponse> Reactions { get; set; } = Array.Empty<MessageReactionSummaryResponse>();
}