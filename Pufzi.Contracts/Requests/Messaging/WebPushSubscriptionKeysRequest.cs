using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cheile generate de browser
/// pentru criptarea notificărilor Web Push.
/// </summary>
public class WebPushSubscriptionKeysRequest
{
    /// <summary>
    /// Cheia publică a abonamentului Web Push.
    /// </summary>
    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string P256dh { get; set; } = string.Empty;

    /// <summary>
    /// Secretul de autentificare utilizat
    /// pentru criptarea notificărilor Web Push.
    /// </summary>
    [Required]
    [StringLength(128, MinimumLength = 1)]
    public string Auth { get; set; } = string.Empty;
}