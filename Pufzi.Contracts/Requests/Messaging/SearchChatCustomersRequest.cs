using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă criteriile de căutare și paginare
/// a clienților disponibili pentru conversațiile unui business.
/// </summary>
public class SearchChatCustomersRequest
{
    /// <summary>
    /// Textul utilizat pentru căutarea clienților
    /// după numele acestora.
    /// </summary>
    [StringLength(100)]
    public string? Search { get; set; }

    /// <summary>
    /// Indică dacă trebuie returnați doar clienții
    /// pentru care nu există deja o conversație.
    /// </summary>
    public bool OnlyWithoutConversation { get; set; }

    /// <summary>
    /// Numărul paginii solicitate.
    /// </summary>
    [Range(1, 1000000)]
    public int Page { get; set; } = 1;

    /// <summary>
    /// Numărul maxim de clienți returnați pe o pagină.
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}