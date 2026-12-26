namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul paginat al listei
/// de conversații disponibile participantului curent.
/// </summary>
public class ConversationListResponse
{
    /// <summary>
    /// Lista conversațiilor returnate
    /// pentru pagina solicitată.
    /// </summary>
    public IReadOnlyList<ConversationResponse> Items { get; set; } =
        Array.Empty<ConversationResponse>();

    /// <summary>
    /// Numărul paginii curente.
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Numărul maxim de conversații
    /// returnate pe o pagină.
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Numărul total de conversații
    /// care respectă criteriile de filtrare.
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