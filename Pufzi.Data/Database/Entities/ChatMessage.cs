using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class ChatMessage
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid ClientMessageId { get; set; }

    public long Sequence { get; set; }

    public Guid SenderUserId { get; set; }

    public ChatParticipantType SenderType { get; set; }

    public Guid? SenderBusinessMembershipId { get; set; }

    public string? Content { get; set; }

    public Guid? ReplyToMessageId { get; set; }

    public long Version { get; set; } = 1;

    public DateTime CreatedAt { get; set; }

    public DateTime? EditedAt { get; set; }

    public DateTime? DeletedAt { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public User SenderUser { get; set; } = null!;

    public BusinessMembership? SenderBusinessMembership { get; set; }

    public ChatMessage? ReplyToMessage { get; set; }

    public ICollection<ChatMessageAttachment> Attachments { get; set; } = new List<ChatMessageAttachment>();

    public ICollection<ChatMessageReaction> Reactions { get; set; } = new List<ChatMessageReaction>();
}