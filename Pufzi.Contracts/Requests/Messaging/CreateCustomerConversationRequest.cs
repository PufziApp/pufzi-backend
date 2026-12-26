using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea unui client de a iniția
/// o conversație cu un business.
/// </summary>
public class CreateCustomerConversationRequest
{
    /// <summary>
    /// Identificatorul unic al business-ului
    /// cu care clientul dorește să comunice.
    /// </summary>
    [Required]
    public Guid BusinessId { get; set; }
}