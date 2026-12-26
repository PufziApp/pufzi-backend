using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    private static void ValidateConversationId(
        Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }
    }

    private static void ValidateAttachmentId(
        Guid attachmentId)
    {
        if (attachmentId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul atașamentului este invalid.",
                nameof(attachmentId));
        }
    }

    private static (
        string FileName,
        ChatAttachmentType Type,
        string ContentType)
        ValidateCreateRequest(
            CreateChatAttachmentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var fileName =
            ChatAttachmentPolicy.NormalizeFileName(
                request.OriginalFileName);

        var format =
            ChatAttachmentPolicy.ValidateMetadata(
                fileName,
                request.ContentType,
                request.SizeBytes);

        return (
            fileName,
            format.Type,
            format.ContentType);
    }

    private static bool IsAttachmentOwner(
        ChatMessageAttachment attachment,
        ConversationParticipant participant)
    {
        return
            attachment.ConversationId ==
                participant.ConversationId &&

            attachment.UploadedByUserId ==
                participant.UserId &&

            attachment.UploadedByType ==
                participant.Type &&

            attachment.UploadedByBusinessMembershipId ==
                participant.BusinessMembershipId;
    }

    private static void RequireAttachmentOwnership(
        ChatMessageAttachment attachment,
        ConversationParticipant participant)
    {
        if (!IsAttachmentOwner(
                attachment,
                participant) ||
            attachment.CreatedAt < participant.JoinedAt)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
        }
    }

    private static void EnsureAttachmentNotExpired(
        ChatMessageAttachment attachment,
        DateTime nowUtc)
    {
        if (!attachment.ExpiresAt.HasValue ||
            attachment.ExpiresAt.Value <= nowUtc)
        {
            throw new InvalidOperationException(
                "Atașamentul a expirat.");
        }
    }

    private async Task EnsurePendingAttachmentLimitAsync(
        ConversationParticipant participant,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var pendingCount =
            await _dbContext.ChatMessageAttachments
                .AsNoTracking()
                .CountAsync(
                    x =>
                        x.UploadedByUserId ==
                            participant.UserId &&

                        x.UploadedByType ==
                            participant.Type &&

                        x.UploadedByBusinessMembershipId ==
                            participant.BusinessMembershipId &&

                        x.ChatMessageId == null &&

                        x.ExpiresAt.HasValue &&

                        x.ExpiresAt.Value > nowUtc &&

                        x.DeletedAt == null &&

                        (
                            x.Status ==
                                ChatAttachmentStatus.PendingUpload ||

                            x.Status ==
                                ChatAttachmentStatus.PendingValidation ||

                            x.Status ==
                                ChatAttachmentStatus.Ready
                        ),
                    cancellationToken);

        if (pendingCount >=
            ChatAttachmentPolicy.MaxPendingAttachments)
        {
            throw new InvalidOperationException(
                "Ai atins numărul maxim de atașamente " +
                "neutilizate. Trimite sau șterge " +
                "atașamentele existente.");
        }
    }

    private async Task<bool> HasOtherActiveParticipantsAsync(
        ConversationParticipant participant,
        CancellationToken cancellationToken)
    {
        return await _dbContext.ConversationParticipants
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.ConversationId ==
                        participant.ConversationId &&

                    x.Id != participant.Id &&

                    x.IsActive &&

                    x.LeftAt == null &&

                    x.User.IsActive &&

                    x.User.EmailConfirmed &&

                    (
                        (
                            x.Type ==
                                ChatParticipantType.Customer &&

                            x.BusinessMembershipId == null &&

                            x.Conversation.Type ==
                                ConversationType.CustomerBusiness &&

                            x.Conversation.CustomerUserId ==
                                x.UserId
                        )
                        ||
                        (
                            x.Type ==
                                ChatParticipantType.BusinessMember &&

                            x.BusinessMembership != null &&

                            x.BusinessMembership.IsActive &&

                            x.BusinessMembership.RemovedAt == null &&

                            x.BusinessMembership.UserId ==
                                x.UserId &&

                            x.BusinessMembership.BusinessId ==
                                x.Conversation.BusinessId &&

                            (
                                x.BusinessMembership.Role ==
                                    BusinessRole.Owner ||

                                x.BusinessMembership.Role ==
                                    BusinessRole.Receptionist ||

                                x.BusinessMembership.Role ==
                                    BusinessRole.Groomer
                            )
                        )
                    ),
                cancellationToken);
    }

    private static string BuildBlobName(
        Guid businessId,
        Guid conversationId,
        Guid attachmentId)
    {
        return
            $"messaging/{businessId:N}/" +
            $"{conversationId:N}/{attachmentId:N}";
    }

    private static string BuildUploadUrl(
        Guid conversationId,
        Guid attachmentId)
    {
        return
            $"/api/messaging/conversations/" +
            $"{conversationId:D}/attachments/" +
            $"{attachmentId:D}/upload";
    }
}