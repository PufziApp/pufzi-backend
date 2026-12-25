using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    public async Task<MessageResponse> DeleteMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        DeleteMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateConversationId(conversationId);

        ValidateMessageId(messageId);

        ValidateExpectedVersion(
            request.ExpectedVersion);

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

        var conversation =
            await LockConversationAsync(
                businessId,
                conversationId,
                cancellationToken);

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        if (participant.Id != initialParticipant.Id ||
            participant.JoinedAt != initialParticipant.JoinedAt)
        {
            throw new InvalidOperationException(
                "Participarea la conversație s-a modificat. " +
                "Reîncarcă istoricul mesajelor.");
        }

        var message =
            await LockVisibleMessageAsync(
                conversation,
                participant,
                messageId,
                cancellationToken);

        RequireMessageOwnership(
            message,
            participant);

        RequireExpectedVersion(
            message,
            request.ExpectedVersion);

        if (message.DeletedAt.HasValue)
        {
            var deletedResponse =
                await BuildMessageResponseAsync(
                    conversation,
                    participant,
                    message.Id,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return deletedResponse;
        }

        var nowUtc = DateTime.UtcNow;

        RequireDeleteWindow(
            message,
            nowUtc);

        message.Content = null;

        message.DeletedAt = nowUtc;

        message.Version = checked(
            message.Version + 1);

        await MarkMessageAttachmentsAsDeletedAsync(
            conversation.Id,
            message.Id,
            nowUtc,
            cancellationToken);

        await RemoveMessageReactionsAsync(
            message.Id,
            cancellationToken);

        _chatOutboxWriter.Enqueue(
            new ChatOutboxWriteRequest
            {
                ConversationId = conversation.Id,

                ChatMessageId = message.Id,

                Type = ChatEventType.MessageDeleted
            });

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        var response =
            await BuildMessageResponseAsync(
                conversation,
                participant,
                message.Id,
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private async Task MarkMessageAttachmentsAsDeletedAsync(
        Guid conversationId,
        Guid messageId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var attachments =
            await _dbContext.ChatMessageAttachments
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "ChatMessageAttachments"
                    WHERE "ConversationId" = {conversationId}
                      AND "ChatMessageId" = {messageId}
                    ORDER BY "Id"
                    FOR UPDATE
                    """)
                .AsTracking()
                .ToListAsync(cancellationToken);

        foreach (var attachment in attachments)
        {
            if (attachment.Status ==
                ChatAttachmentStatus.Deleted)
            {
                continue;
            }

            attachment.Status =
                ChatAttachmentStatus.Deleted;

            attachment.DeletedAt = nowUtc;

            attachment.UpdatedAt = nowUtc;

            attachment.ExpiresAt = null;
        }
    }

    private async Task RemoveMessageReactionsAsync(
        Guid messageId,
        CancellationToken cancellationToken)
    {
        await _dbContext.ChatMessageReactions
            .Where(x => x.ChatMessageId == messageId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}