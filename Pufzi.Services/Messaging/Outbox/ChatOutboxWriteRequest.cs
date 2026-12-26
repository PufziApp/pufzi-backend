using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxWriteRequest
{
    public required Guid ConversationId { get; init; }

    public Guid? ChatMessageId { get; init; }

    public required ChatEventType Type { get; init; }

    public IReadOnlyDictionary<string, string> Data { get; init; } = new Dictionary<string, string>();
}