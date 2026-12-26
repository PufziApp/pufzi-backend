using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă criteriile de filtrare și paginare
/// a reacțiilor asociate unui mesaj.
/// </summary>
public class GetMessageReactionsRequest
{
    /// <summary>
    /// Caracterul sau secvența emoji după care
    /// trebuie filtrate reacțiile.
    /// </summary>
    [StringLength(64, MinimumLength = 1)]
    public string? Emoji { get; set; }

    /// <summary>
    /// Numărul paginii solicitate.
    /// </summary>
    [Range(1, 1000000)]
    public int Page { get; set; } = 1;

    /// <summary>
    /// Numărul maxim de reacții returnate
    /// pe o pagină.
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}