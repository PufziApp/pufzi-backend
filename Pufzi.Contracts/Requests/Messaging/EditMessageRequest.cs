using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de editare a conținutului
/// unui mesaj existent.
/// </summary>
public class EditMessageRequest
{
    /// <summary>
    /// Noul conținut textual al mesajului.
    /// </summary>
    [Required]
    [StringLength(4000, MinimumLength = 1)]
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Versiunea mesajului cunoscută de client,
    /// utilizată pentru prevenirea modificărilor concurente.
    /// </summary>
    [Range(typeof(long), "1", "9223372036854775807")]
    public long ExpectedVersion { get; set; }
}