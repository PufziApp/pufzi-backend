namespace Pufzi.Contracts.Notifications.Responses;

public sealed class WebPushSubscriptionResponse
{
    public Guid Id { get; set; }

    public string Language { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public long RegistrationVersion { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastSeenAt { get; set; }

    public DateTime? ExpiresAt { get; set; }
}