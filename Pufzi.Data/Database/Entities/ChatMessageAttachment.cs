using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class ChatMessageAttachment
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid? ChatMessageId { get; set; }

    public Guid UploadedByUserId { get; set; }

    public ChatParticipantType UploadedByType { get; set; }

    public Guid? UploadedByBusinessMembershipId { get; set; }

    public ChatAttachmentType Type { get; set; }

    public ChatAttachmentStatus Status { get; set; } = ChatAttachmentStatus.PendingUpload;

    public string OriginalFileName { get; set; } = null!;

    public string BlobName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public long SizeBytes { get; set; }

    public string? Sha256Hash { get; set; }

    public string? RejectionReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? UploadedAt { get; set; }

    public DateTime? ValidatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime? BlobDeletedAt { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public ChatMessage? ChatMessage { get; set; }

    public User UploadedByUser { get; set; } = null!;

    public BusinessMembership? UploadedByBusinessMembership { get; set; }
}