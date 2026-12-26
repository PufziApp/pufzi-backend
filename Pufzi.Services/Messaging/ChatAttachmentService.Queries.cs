using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    public ChatAttachmentLimitsResponse GetLimits()
    {
        return new ChatAttachmentLimitsResponse
        {
            MaxAttachmentsPerMessage =
                ChatAttachmentPolicy.MaxAttachmentsPerMessage,

            MaxImageSizeBytes =
                ChatAttachmentPolicy.MaxImageSizeBytes,

            MaxDocumentSizeBytes =
                ChatAttachmentPolicy.MaxDocumentSizeBytes,

            MaxTotalAttachmentSizeBytes =
                ChatAttachmentPolicy.MaxTotalMessageSizeBytes,

            MaxPendingAttachmentsPerActor =
                ChatAttachmentPolicy.MaxPendingAttachments,

            PendingAttachmentExpirationMinutes =
                (int)ChatAttachmentPolicy
                    .UploadLifetime.TotalMinutes,

            AllowedImageExtensions =
                ChatAttachmentPolicy.GetAllowedExtensions(
                    ChatAttachmentType.Image),

            AllowedDocumentExtensions =
                ChatAttachmentPolicy.GetAllowedExtensions(
                    ChatAttachmentType.Document),

            AllowedImageContentTypes =
                ChatAttachmentPolicy.GetAllowedContentTypes(
                    ChatAttachmentType.Image),

            AllowedDocumentContentTypes =
                ChatAttachmentPolicy.GetAllowedContentTypes(
                    ChatAttachmentType.Document)
        };
    }

    public async Task<ChatAttachmentStatusResponse>
        GetAttachmentStatusAsync(
            ChatActorContext actor,
            Guid conversationId,
            Guid attachmentId,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);
        ValidateAttachmentId(attachmentId);

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var attachment =
            await _chatAccessService
                .RequireAttachmentAccessAsync(
                    actor,
                    conversationId,
                    attachmentId,
                    cancellationToken);

        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                conversationId,
                cancellationToken);

        EnsureAttachmentVisibility(
            attachment,
            participant);

        return MapUploadStatus(
            attachment,
            participant);
    }

    private static void EnsureAttachmentVisibility(
        ChatMessageAttachment attachment,
        ConversationParticipant participant)
    {
        if (attachment.ConversationId !=
            participant.ConversationId)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
        }

        if (!attachment.ChatMessageId.HasValue)
        {
            RequireAttachmentOwnership(
                attachment,
                participant);

            return;
        }

        var message = attachment.ChatMessage;

        if (message is null ||
            message.Id != attachment.ChatMessageId.Value ||
            message.ConversationId !=
                participant.ConversationId ||
            message.Sequence <
                participant.VisibleFromSequence ||
            message.DeletedAt.HasValue ||
            attachment.Status !=
                ChatAttachmentStatus.Ready ||
            attachment.DeletedAt.HasValue ||
            attachment.BlobDeletedAt.HasValue)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
        }
    }
}