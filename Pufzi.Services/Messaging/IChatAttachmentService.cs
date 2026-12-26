using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IChatAttachmentService
{
    ChatAttachmentLimitsResponse GetLimits();

    Task<CreateChatAttachmentResponse> CreateAttachmentAsync(
        ChatActorContext actor,
        Guid conversationId,
        CreateChatAttachmentRequest request,
        CancellationToken cancellationToken = default);

    Task<ChatAttachmentStatusResponse> UploadAttachmentAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        Stream content,
        long contentLength,
        CancellationToken cancellationToken = default);

    Task<ChatAttachmentStatusResponse> GetAttachmentStatusAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<DeleteChatAttachmentResponse> DeleteAttachmentAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<ChatAttachmentDownloadResult> DownloadAttachmentAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}