using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de ștergere
/// a unui mesaj existent.
/// </summary>
public class DeleteMessageRequest
{
    /// <summary>
    /// Versiunea mesajului cunoscută de client,
    /// utilizată pentru prevenirea modificărilor concurente.
    /// </summary>
    [Range(typeof(long), "1", "9223372036854775807")]
    public long ExpectedVersion { get; set; }
}