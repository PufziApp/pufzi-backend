using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    public async Task<DeleteChatAttachmentResponse>
        DeleteAttachmentAsync(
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

        var businessId =
            initialParticipant.Conversation.BusinessId;

        ChatMessageAttachment attachment;

        var wasDeleted = false;

        await using (
            var transaction =
                await _dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken))
        {
            await _chatMembershipService.LockBusinessAsync(
                businessId,
                cancellationToken);

            var participant =
                await RequireSameUploadParticipantAsync(
                    actor,
                    initialParticipant,
                    conversationId,
                    cancellationToken);

            attachment =
                await LoadUploadAttachmentAsync(
                    conversationId,
                    attachmentId,
                    cancellationToken);

            RequireAttachmentOwnership(
                attachment,
                participant);

            if (attachment.ChatMessageId.HasValue)
            {
                throw new InvalidOperationException(
                    "Atașamentul este asociat unui mesaj. " +
                    "Acesta nu poate fi șters separat.");
            }

            if (attachment.Status ==
                ChatAttachmentStatus.PendingValidation)
            {
                throw new InvalidOperationException(
                    "Atașamentul este în curs de procesare.");
            }

            if (attachment.Status !=
                ChatAttachmentStatus.Deleted)
            {
                var nowUtc = DateTime.UtcNow;

                var affectedRows =
                    await _dbContext.ChatMessageAttachments
                        .Where(x =>
                            x.Id == attachmentId &&
                            x.ConversationId ==
                                conversationId &&
                            x.ChatMessageId == null &&
                            x.DeletedAt == null &&
                            (
                                x.Status ==
                                    ChatAttachmentStatus.PendingUpload ||

                                x.Status ==
                                    ChatAttachmentStatus.Ready ||

                                x.Status ==
                                    ChatAttachmentStatus.Rejected
                            ))
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    x => x.Status,
                                    ChatAttachmentStatus.Deleted)
                                .SetProperty(
                                    x => x.DeletedAt,
                                    (DateTime?)nowUtc)
                                .SetProperty(
                                    x => x.UpdatedAt,
                                    nowUtc),
                            cancellationToken);

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Starea atașamentului s-a modificat.");
                }

                attachment.Status =
                    ChatAttachmentStatus.Deleted;

                attachment.DeletedAt = nowUtc;

                attachment.UpdatedAt = nowUtc;

                wasDeleted = true;
            }

            await transaction.CommitAsync(
                cancellationToken);
        }

        if (!attachment.BlobDeletedAt.HasValue)
        {
            await TryDeleteAttachmentBlobAsync(
                attachment);
        }

        return new DeleteChatAttachmentResponse
        {
            Id = attachment.Id,

            ConversationId =
                attachment.ConversationId,

            WasDeleted = wasDeleted,

            Status = attachment.Status.ToString(),

            DeletedAt = attachment.DeletedAt
        };
    }

    private async Task TryDeleteAttachmentBlobAsync(
        ChatMessageAttachment attachment)
    {
        try
        {
            using var cleanupSource =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(15));

            var cleanupToken =
                cleanupSource.Token;

            await _privateBlobStorage.DeleteIfExistsAsync(
                attachment.BlobName,
                cleanupToken);

            var nowUtc = DateTime.UtcNow;

            await _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Id == attachment.Id &&
                    x.ConversationId ==
                        attachment.ConversationId &&
                    x.Status ==
                        ChatAttachmentStatus.Deleted &&
                    x.ChatMessageId == null &&
                    x.BlobDeletedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.BlobDeletedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    cleanupToken);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Chat attachment blob deletion failed: " +
                "{0}, {1}",
                attachment.Id,
                exception.GetType().Name);
        }
    }
}