namespace Pufzi.Data.Database.Entities;

public class WebPushSubscription
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SessionId { get; set; }

    public string Endpoint { get; set; } = null!;

    public string EndpointHash { get; set; } = null!;

    public string P256dh { get; set; } = null!;

    public string Auth { get; set; } = null!;

    public string Language { get; set; } = "ro";

    public string? UserAgent { get; set; }

    public bool IsActive { get; set; } = true;

    public long RegistrationVersion { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? LastSeenAt { get; set; }

    public DateTime? LastSuccessfulPushAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime? DeactivatedAt { get; set; }

    public User User { get; set; } = null!;
}