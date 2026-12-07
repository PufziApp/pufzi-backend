using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă criteriile de încărcare și paginare
/// a mesajelor din cadrul unei conversații.
/// </summary>
public class GetMessagesRequest
{
    /// <summary>
    /// Secvența înaintea căreia trebuie încărcate
    /// mesajele mai vechi.
    /// </summary>
    [Range(typeof(long), "1", "9223372036854775807")]
    public long? BeforeSequence { get; set; }

    /// <summary>
    /// Secvența după care trebuie încărcate
    /// mesajele mai noi.
    /// </summary>
    [Range(typeof(long), "0", "9223372036854775807")]
    public long? AfterSequence { get; set; }

    /// <summary>
    /// Numărul maxim de mesaje returnate
    /// în cadrul unei cereri.
    /// </summary>
    [Range(1, 100)]
    public int Limit { get; set; } = 50;
}