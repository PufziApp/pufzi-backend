namespace Pufzi.Data.Database.Entities;

public sealed class NotificationEvent
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NotificationId { get; set; }

    public string IdempotencyKey { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}