using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging;

public interface IChatAccessService
{
    Task<BusinessMembership> RequireBusinessMembershipAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken = default);

    Task<ConversationParticipant> RequireConversationAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<ChatMessage> RequireMessageAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default);

    Task<ChatMessageAttachment> RequireAttachmentAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<bool> CanStartCustomerConversationAsync(
        ChatActorContext actor,
        Guid customerUserId,
        CancellationToken cancellationToken = default);
}