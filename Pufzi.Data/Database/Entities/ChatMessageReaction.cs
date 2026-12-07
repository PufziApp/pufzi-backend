using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class ChatMessageReaction
{
    public Guid Id { get; set; }

    public Guid ChatMessageId { get; set; }

    public Guid UserId { get; set; }

    public ChatParticipantType ParticipantType { get; set; }

    public Guid? BusinessMembershipId { get; set; }

    public string Emoji { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ChatMessage ChatMessage { get; set; } = null!;

    public User User { get; set; } = null!;

    public BusinessMembership? BusinessMembership { get; set; }
}