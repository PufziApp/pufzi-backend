using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de marcare a mesajelor
/// dintr-o conversație ca fiind citite.
/// </summary>
public class MarkMessagesAsReadRequest
{
    /// <summary>
    /// Ultima secvență a mesajelor citite
    /// de participantul curent.
    /// </summary>
    [Range(typeof(long), "1", "9223372036854775807")]
    public long LastReadSequence { get; set; }
}