using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de actualizare a stării
/// notificărilor unei conversații.
/// </summary>
public class UpdateConversationMuteRequest
{
    /// <summary>
    /// Indică dacă notificările conversației
    /// trebuie dezactivate pentru participantul curent.
    /// </summary>
    [Required]
    [JsonRequired]
    public bool IsMuted { get; set; }
}