using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de creare a unui atașament
/// care urmează să fie încărcat într-o conversație.
/// </summary>
public class CreateChatAttachmentRequest
{
    /// <summary>
    /// Numele original al fișierului
    /// care urmează să fie încărcat.
    /// </summary>
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>
    /// Tipul MIME declarat al fișierului.
    /// </summary>
    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Dimensiunea declarată a fișierului,
    /// exprimată în octeți.
    /// </summary>
    [Range(typeof(long), "1", "20971520")]
    public long SizeBytes { get; set; }
}