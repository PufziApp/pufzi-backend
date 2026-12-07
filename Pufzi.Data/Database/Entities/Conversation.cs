using Pufzi.Data.Database.Enums;

namespace Pufzi.Data.Database.Entities;

public class Conversation
{
    public Guid Id { get; set; }

    public Guid BusinessId { get; set; }

    public ConversationType Type { get; set; }

    public Guid? CustomerUserId { get; set; }

    public long LastMessageSequence { get; set; }

    public DateTime? LastMessageAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Business Business { get; set; } = null!;

    public User? CustomerUser { get; set; }

    public ICollection<ConversationParticipant> Participants { get; set; } = new List<ConversationParticipant>();

    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}