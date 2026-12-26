namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul paginat al reacțiilor
/// asociate unui mesaj.
/// </summary>
public class MessageReactionListResponse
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
    /// Lista reacțiilor individuale vizibile
    /// participantului curent.
    /// </summary>
    public IReadOnlyList<MessageReactionResponse> Items { get; set; } = Array.Empty<MessageReactionResponse>();

    /// <summary>
    /// Lista reacțiilor agregate după emoji,
    /// indiferent de filtrul aplicat listei individuale.
    /// </summary>
    public IReadOnlyList<MessageReactionSummaryResponse> Summary { get; set; } = Array.Empty<MessageReactionSummaryResponse>();

    /// <summary>
    /// Numărul paginii curente.
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Numărul maxim de reacții returnate pe o pagină.
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Numărul total al reacțiilor individuale
    /// care respectă criteriile de filtrare și vizibilitate.
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// Numărul total de pagini disponibile.
    /// </summary>
    public int TotalPages { get; set; }

    /// <summary>
    /// Indică dacă există o pagină următoare.
    /// </summary>
    public bool HasNextPage { get; set; }

    /// <summary>
    /// Indică dacă există o pagină anterioară.
    /// </summary>
    public bool HasPreviousPage { get; set; }
}