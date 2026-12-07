using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IChatReadStateService
{
    Task<ConversationReadStateResponse> GetReadStateAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<ConversationReadReceiptsResponse> GetReadReceiptsAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<MarkMessagesAsReadResponse> MarkMessagesAsReadAsync(
        ChatActorContext actor,
        Guid conversationId,
        MarkMessagesAsReadRequest request,
        CancellationToken cancellationToken = default);

    Task<UnreadMessageCountResponse> GetUnreadCountAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken = default);
}