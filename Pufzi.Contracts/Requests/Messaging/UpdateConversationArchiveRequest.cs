using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de actualizare a stării
/// de arhivare a unei conversații.
/// </summary>
public class UpdateConversationArchiveRequest
{
    /// <summary>
    /// Indică dacă conversația trebuie arhivată
    /// pentru participantul curent.
    /// </summary>
    [Required]
    [JsonRequired]
    public bool IsArchived { get; set; }
}