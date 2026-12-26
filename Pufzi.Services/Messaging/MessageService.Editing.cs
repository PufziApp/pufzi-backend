using System.Data;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    public async Task<MessageResponse> EditMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        EditMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateConversationId(conversationId);

        ValidateMessageId(messageId);

        ValidateExpectedVersion(
            request.ExpectedVersion);

        var content = ValidateEditedContent(
            request.Content);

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

        RequireMessageNotDeleted(message);

        RequireExpectedVersion(
            message,
            request.ExpectedVersion);

        var nowUtc = DateTime.UtcNow;

        RequireEditWindow(
            message,
            nowUtc);

        if (string.IsNullOrWhiteSpace(message.Content))
        {
            throw new InvalidOperationException(
                "Mesajele care conțin doar atașamente " +
                "nu pot fi editate.");
        }

        if (string.Equals(
                message.Content,
                content,
                StringComparison.Ordinal))
        {
            var unchangedResponse =
                await BuildMessageResponseAsync(
                    conversation,
                    participant,
                    message.Id,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return unchangedResponse;
        }

        message.Content = content;

        message.EditedAt = nowUtc;

        message.Version = checked(
            message.Version + 1);

        _chatOutboxWriter.Enqueue(
            new ChatOutboxWriteRequest
            {
                ConversationId = conversation.Id,

                ChatMessageId = message.Id,

                Type = ChatEventType.MessageEdited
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
}