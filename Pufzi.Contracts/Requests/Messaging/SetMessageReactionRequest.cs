using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de adăugare sau modificare
/// a unei reacții la un mesaj.
/// </summary>
public class SetMessageReactionRequest
{
    /// <summary>
    /// Caracterul sau secvența emoji utilizată
    /// pentru reacția la mesaj.
    /// </summary>
    [Required]
    [StringLength(64, MinimumLength = 1)]
    public string Emoji { get; set; } = string.Empty;
}