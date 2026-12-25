using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Mapping;
using Pufzi.Services.Messaging.Outbox;
using Pufzi.Services.Messaging.Security;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    public async Task<MessageResponse> SendMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        SendMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);

        var content = ValidateSendMessageRequest(request);

        var attachmentIds = request.AttachmentIds.ToArray();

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

        var existingMessage =
            await FindExistingMessageAsync(
                participant,
                request.ClientMessageId,
                cancellationToken);

        if (existingMessage is not null)
        {
            if (existingMessage.Sequence <
                participant.VisibleFromSequence)
            {
                throw new InvalidOperationException(
                    "Identificatorul mesajului a fost deja utilizat.");
            }

            var existingResponse =
                await BuildMessageResponseAsync(
                    conversation,
                    participant,
                    existingMessage.Id,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return existingResponse;
        }

        var rateLimit =
            _chatRateLimitService.TryAcquireMessageSend(
                participant.UserId,
                conversationId);

        if (!rateLimit.IsAllowed)
        {
            throw new ChatRateLimitExceededException(
                rateLimit.RetryAfter);
        }

        var canSendMessages =
            await CanSendMessagesAsync(
                participant,
                cancellationToken);

        if (!canSendMessages)
        {
            throw new InvalidOperationException(
                "Conversația nu are alți participanți activi.");
        }

        await ValidateReplyAsync(
            conversation,
            participant,
            request.ReplyToMessageId,
            cancellationToken);

        var attachments =
            await GetValidatedAttachmentsAsync(
                conversation,
                participant,
                attachmentIds,
                DateTime.UtcNow,
                cancellationToken);

        var nowUtc = DateTime.UtcNow;

        if (attachments.Any(x =>
                !x.ExpiresAt.HasValue ||
                x.ExpiresAt.Value <= nowUtc))
        {
            throw new InvalidOperationException(
                "Unul sau mai multe atașamente au expirat.");
        }

        var sequence = checked(
            conversation.LastMessageSequence + 1);

        var message = new ChatMessage
        {
            Id = Guid.NewGuid(),

            ConversationId = conversation.Id,

            ClientMessageId = request.ClientMessageId,

            Sequence = sequence,

            SenderUserId = participant.UserId,

            SenderType = participant.Type,

            SenderBusinessMembershipId =
                participant.BusinessMembershipId,

            Content = content,

            ReplyToMessageId =
                request.ReplyToMessageId,

            Version = 1,

            CreatedAt = nowUtc,

            EditedAt = null,

            DeletedAt = null
        };

        _dbContext.ChatMessages.Add(message);

        foreach (var attachment in attachments)
        {
            attachment.ChatMessageId = message.Id;

            attachment.ExpiresAt = null;

            attachment.UpdatedAt = nowUtc;
        }

        conversation.LastMessageSequence = sequence;

        conversation.LastMessageAt = nowUtc;

        conversation.UpdatedAt = nowUtc;

        _chatOutboxWriter.Enqueue(
            new ChatOutboxWriteRequest
            {
                ConversationId = conversation.Id,

                ChatMessageId = message.Id,

                Type = ChatEventType.MessageCreated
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

    private async Task<Conversation> LockConversationAsync(
        Guid businessId,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Blocarea conversației necesită " +
                "o tranzacție activă.");
        }

        var conversations =
            await _dbContext.Conversations
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "Conversations"
                    WHERE "Id" = {conversationId}
                      AND "BusinessId" = {businessId}
                    FOR UPDATE
                    """)
                .AsTracking()
                .ToListAsync(cancellationToken);

        return conversations.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");
    }

    private async Task<ChatMessage?> FindExistingMessageAsync(
        ConversationParticipant participant,
        Guid clientMessageId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.ChatMessages
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.ConversationId ==
                        participant.ConversationId &&

                    x.ClientMessageId ==
                        clientMessageId &&

                    x.SenderUserId ==
                        participant.UserId &&

                    x.SenderType ==
                        participant.Type &&

                    x.SenderBusinessMembershipId ==
                        participant.BusinessMembershipId,
                cancellationToken);
    }

    private async Task<MessageResponse>
        BuildMessageResponseAsync(
            Conversation conversation,
            ConversationParticipant participant,
            Guid messageId,
            CancellationToken cancellationToken)
    {
        var conversationDetails =
            await _dbContext.Conversations
                .AsNoTracking()
                .Include(x => x.Business)
                .SingleAsync(
                    x => x.Id == conversation.Id,
                    cancellationToken);

        var message =
            await IncludeMessageDetails(
                    GetVisibleMessages(
                        conversationDetails,
                        participant))
                .SingleOrDefaultAsync(
                    x => x.Id == messageId,
                    cancellationToken)
            ?? throw new KeyNotFoundException(
                "Mesajul nu a fost găsit.");

        var canSendMessages =
            await CanSendMessagesAsync(
                participant,
                cancellationToken);

        return MessageMapper.Map(
            conversationDetails,
            participant,
            message,
            canSendMessages,
            DateTime.UtcNow,
            ResolveAvatarUrl);
    }
}