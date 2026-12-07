using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de înregistrare sau actualizare
/// a unui abonament pentru notificările Web Push.
/// </summary>
public class RegisterWebPushSubscriptionRequest
{
    /// <summary>
    /// Adresa serviciului Web Push
    /// generată de browser pentru abonamentul curent.
    /// </summary>
    [Required]
    [StringLength(4096, MinimumLength = 1)]
    [Url]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>
    /// Cheile utilizate pentru criptarea
    /// notificărilor Web Push.
    /// </summary>
    [Required]
    public WebPushSubscriptionKeysRequest Keys { get; set; } = new();

    /// <summary>
    /// Limba utilizată pentru notificările Web Push.
    /// </summary>
    [Required]
    [RegularExpression("^(ro|en|hu)$")]
    public string Language { get; set; } = "ro";

    /// <summary>
    /// Data și ora expirării abonamentului,
    /// exprimată în milisecunde Unix,
    /// dacă browserul furnizează această informație.
    /// </summary>
    [Range(typeof(long), "1", "253402300799999")]
    public long? ExpirationTime { get; set; }

    /// <summary>
    /// Versiunea înregistrării abonamentului,
    /// utilizată pentru prevenirea actualizărilor întârziate.
    /// </summary>
    [Required]
    [Range(typeof(long), "1", "9223372036854775807")]
    public long? RegistrationVersion { get; set; }
}