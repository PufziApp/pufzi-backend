namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConversationSubscription
{
    public required Guid ConversationId { get; init; }

    public required Guid ParticipantId { get; init; }

    public required long VisibleFromSequence { get; init; }

    public required DateTime ParticipantJoinedAt { get; init; }

    public required DateTime SubscribedAt { get; init; }
}