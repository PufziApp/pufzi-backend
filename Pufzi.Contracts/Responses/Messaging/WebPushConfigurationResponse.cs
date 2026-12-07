namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă configurația publică necesară
/// pentru activarea notificărilor Web Push.
/// </summary>
public class WebPushConfigurationResponse
{
    /// <summary>
    /// Indică dacă notificările Web Push
    /// sunt activate în backend.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Cheia publică VAPID utilizată de browser
    /// pentru crearea abonamentelor Web Push.
    /// </summary>
    public string? VapidPublicKey { get; set; }
}