namespace Pufzi.Contracts.Notifications.Responses;

public sealed class WebPushConfigurationResponse
{
    public bool Enabled { get; set; }

    public string? PublicKey { get; set; }
}