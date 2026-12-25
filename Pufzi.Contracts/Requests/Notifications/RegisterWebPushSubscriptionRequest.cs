namespace Pufzi.Contracts.Notifications.Requests;

public sealed class RegisterWebPushSubscriptionRequest
{
    public required string Endpoint { get; set; }

    public required string P256dh { get; set; }

    public required string Auth { get; set; }

    public required string Language { get; set; }

    public required long RegistrationVersion { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }
}