namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul paginat al căutării
/// clienților disponibili pentru conversațiile unui business.
/// </summary>
public class ChatCustomerSearchResponse
{
    /// <summary>
    /// Identificatorul unic al business-ului
    /// pentru care a fost efectuată căutarea.
    /// </summary>
    public Guid BusinessId { get; set; }

    /// <summary>
    /// Lista clienților care respectă
    /// criteriile de căutare și eligibilitate.
    /// </summary>
    public IReadOnlyList<ChatCustomerResponse> Items { get; set; } =
        Array.Empty<ChatCustomerResponse>();

    /// <summary>
    /// Numărul paginii curente.
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Numărul maxim de clienți returnați pe o pagină.
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Numărul total al clienților care respectă
    /// criteriile de căutare și eligibilitate.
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