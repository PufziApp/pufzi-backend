using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IMessageService
{
    Task<MessageListResponse> GetMessagesAsync(
        ChatActorContext actor,
        Guid conversationId,
        GetMessagesRequest request,
        CancellationToken cancellationToken = default);

    Task<MessageResponse> GetMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default);

    Task<MessageResponse> SendMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        SendMessageRequest request,
        CancellationToken cancellationToken = default);

    Task<MessageResponse> EditMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        EditMessageRequest request,
        CancellationToken cancellationToken = default);

    Task<MessageResponse> DeleteMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        DeleteMessageRequest request,
        CancellationToken cancellationToken = default);
}