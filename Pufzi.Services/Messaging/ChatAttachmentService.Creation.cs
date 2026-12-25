using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    public async Task<CreateChatAttachmentResponse>
        CreateAttachmentAsync(
            ChatActorContext actor,
            Guid conversationId,
            CreateChatAttachmentRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);

        var metadata = ValidateCreateRequest(request);

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var businessId =
            initialParticipant.Conversation.BusinessId;

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        await _chatMembershipService.LockBusinessAsync(
            businessId,
            cancellationToken);

        var lockedUserIds =
            await _dbContext.Users
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "Users"
                    WHERE "Id" = {actor.UserId}
                    FOR UPDATE
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        if (lockedUserIds.Count != 1)
        {
            throw new UnauthorizedAccessException(
                "Utilizatorul nu mai este disponibil.");
        }

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        if (participant.Id != initialParticipant.Id ||
            participant.JoinedAt !=
                initialParticipant.JoinedAt ||
            participant.Conversation.BusinessId != businessId)
        {
            throw new InvalidOperationException(
                "Participarea la conversație s-a modificat. " +
                "Reîncarcă conversația.");
        }

        var hasOtherParticipants =
            await HasOtherActiveParticipantsAsync(
                participant,
                cancellationToken);

        if (!hasOtherParticipants)
        {
            throw new InvalidOperationException(
                "Conversația nu are alți participanți activi.");
        }

        var nowUtc = DateTime.UtcNow;

        await EnsurePendingAttachmentLimitAsync(
            participant,
            nowUtc,
            cancellationToken);

        var attachmentId = Guid.NewGuid();

        var expiresAt =
            nowUtc.Add(
                ChatAttachmentPolicy.UploadLifetime);

        var attachment = new ChatMessageAttachment
        {
            Id = attachmentId,

            ConversationId = conversationId,

            ChatMessageId = null,

            UploadedByUserId =
                participant.UserId,

            UploadedByType =
                participant.Type,

            UploadedByBusinessMembershipId =
                participant.BusinessMembershipId,

            Type = metadata.Type,

            Status =
                ChatAttachmentStatus.PendingUpload,

            OriginalFileName =
                metadata.FileName,

            BlobName = BuildBlobName(
                businessId,
                conversationId,
                attachmentId),

            ContentType =
                metadata.ContentType,

            SizeBytes =
                request.SizeBytes,

            Sha256Hash = null,

            RejectionReason = null,

            CreatedAt = nowUtc,

            UpdatedAt = nowUtc,

            UploadedAt = null,

            ValidatedAt = null,

            DeletedAt = null,

            BlobDeletedAt = null,

            ExpiresAt = expiresAt
        };

        _dbContext.ChatMessageAttachments.Add(
            attachment);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return new CreateChatAttachmentResponse
        {
            Id = attachment.Id,

            ConversationId =
                attachment.ConversationId,

            Type = attachment.Type.ToString(),

            Status = attachment.Status.ToString(),

            OriginalFileName =
                attachment.OriginalFileName,

            ContentType =
                attachment.ContentType,

            SizeBytes =
                attachment.SizeBytes,

            UploadUrl = BuildUploadUrl(
                conversationId,
                attachmentId),

            CreatedAt = attachment.CreatedAt,

            ExpiresAt = expiresAt
        };
    }
}