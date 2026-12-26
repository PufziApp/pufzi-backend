using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă criteriile de căutare, filtrare
/// și paginare a conversațiilor.
/// </summary>
public class GetConversationsRequest
{
    /// <summary>
    /// Numărul paginii solicitate.
    /// </summary>
    [Range(1, 1000000)]
    public int Page { get; set; } = 1;

    /// <summary>
    /// Numărul maxim de conversații returnate
    /// pe o pagină.
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Textul utilizat pentru căutarea conversațiilor
    /// după numele clientului sau al business-ului.
    /// </summary>
    [StringLength(100)]
    public string? Search { get; set; }

    /// <summary>
    /// Indică dacă trebuie returnate conversațiile
    /// arhivate în locul conversațiilor nearhivate.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// Indică dacă trebuie returnate doar conversațiile
    /// care conțin mesaje necitite.
    /// </summary>
    public bool UnreadOnly { get; set; }

    /// <summary>
    /// Indică dacă trebuie returnate doar conversațiile
    /// pentru care notificările sunt dezactivate.
    /// </summary>
    public bool MutedOnly { get; set; }
}