using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class ConversationParticipant
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid UserId { get; set; }

    public ChatParticipantType Type { get; set; }

    public Guid? BusinessMembershipId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsMuted { get; set; }

    public bool IsArchived { get; set; }

    public long VisibleFromSequence { get; set; } = 1;

    public long LastReadSequence { get; set; }

    public DateTime? LastReadAt { get; set; }

    public DateTime JoinedAt { get; set; }

    public DateTime? LeftAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Conversation Conversation { get; set; } = null!;

    public User User { get; set; } = null!;

    public BusinessMembership? BusinessMembership { get; set; }
}