using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IMessageReactionService
{
    Task<MessageReactionListResponse> GetReactionsAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        GetMessageReactionsRequest request,
        CancellationToken cancellationToken = default);

    Task<MessageReactionUpdateResponse> SetReactionAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        SetMessageReactionRequest request,
        CancellationToken cancellationToken = default);

    Task<MessageReactionUpdateResponse> RemoveReactionAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default);
}