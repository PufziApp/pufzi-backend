using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea unui membru al unui business
/// de a iniția o conversație cu un client.
/// </summary>
public class CreateBusinessConversationRequest
{
    /// <summary>
    /// Identificatorul unic al clientului
    /// cu care business-ul dorește să comunice.
    /// </summary>
    [Required]
    public Guid CustomerUserId { get; set; }
}