using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IConversationService
{
    Task<ConversationResponse> GetOrCreateCustomerConversationAsync(
        ChatActorContext actor,
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<ConversationResponse> GetOrCreateBusinessConversationAsync(
        ChatActorContext actor,
        Guid customerUserId,
        CancellationToken cancellationToken = default);

    Task<ConversationResponse> GetOrCreateTeamConversationAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken = default);

    Task<ConversationListResponse> GetConversationsAsync(
        ChatActorContext actor,
        GetConversationsRequest request,
        CancellationToken cancellationToken = default);

    Task<ConversationDetailsResponse> GetConversationAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<ConversationResponse> SetMutedAsync(
        ChatActorContext actor,
        Guid conversationId,
        bool isMuted,
        CancellationToken cancellationToken = default);

    Task<ConversationResponse> SetArchivedAsync(
        ChatActorContext actor,
        Guid conversationId,
        bool isArchived,
        CancellationToken cancellationToken = default);
}