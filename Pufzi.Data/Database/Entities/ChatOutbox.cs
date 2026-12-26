using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class ChatOutbox
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid? ChatMessageId { get; set; }

    public ChatEventType Type { get; set; }

    public string DataJson { get; set; } = "{}";

    public DateTime CreatedAt { get; set; }

    public DateTime AvailableAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public DateTime? FailedAt { get; set; }

    public DateTime? SignalRProcessedAt { get; set; }

    public DateTime? NotificationsProcessedAt { get; set; }

    public int AttemptCount { get; set; }

    public Guid? LockId { get; set; }

    public DateTime? LockedUntil { get; set; }

    public string? LastError { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public ChatMessage? ChatMessage { get; set; }
}