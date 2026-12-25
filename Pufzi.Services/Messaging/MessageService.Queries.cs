using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Services.Messaging.Mapping;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    public async Task<MessageListResponse> GetMessagesAsync(
        ChatActorContext actor,
        Guid conversationId,
        GetMessagesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);

        ValidateGetMessagesRequest(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var conversation =
            await _dbContext.Conversations
                .AsNoTracking()
                .Include(x => x.Business)
                .SingleOrDefaultAsync(
                    x => x.Id == conversationId,
                    cancellationToken)
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");

        var visibleMessages = GetVisibleMessages(
            conversation,
            participant);

        IQueryable<ChatMessage> pageQuery;

        if (request.AfterSequence.HasValue)
        {
            pageQuery = visibleMessages
                .Where(x =>
                    x.Sequence >
                    request.AfterSequence.Value)
                .OrderBy(x => x.Sequence);
        }
        else
        {
            pageQuery = visibleMessages;

            if (request.BeforeSequence.HasValue)
            {
                pageQuery = pageQuery.Where(x =>
                    x.Sequence <
                    request.BeforeSequence.Value);
            }

            pageQuery = pageQuery
                .OrderByDescending(x => x.Sequence);
        }

        var messages =
            await IncludeMessageDetails(
                    pageQuery.Take(request.Limit))
                .ToListAsync(cancellationToken);

        var orderedMessages = messages
            .OrderBy(x => x.Sequence)
            .ToArray();

        long? firstSequence =
            orderedMessages.Length > 0
                ? orderedMessages[0].Sequence
                : null;

        long? lastSequence =
            orderedMessages.Length > 0
                ? orderedMessages[^1].Sequence
                : null;

        var hasMoreBefore = false;

        var hasMoreAfter = false;

        if (firstSequence.HasValue &&
            lastSequence.HasValue)
        {
            hasMoreBefore =
                await visibleMessages.AnyAsync(
                    x => x.Sequence <
                        firstSequence.Value,
                    cancellationToken);

            hasMoreAfter =
                await visibleMessages.AnyAsync(
                    x => x.Sequence >
                        lastSequence.Value,
                    cancellationToken);
        }
        else if (request.AfterSequence.HasValue)
        {
            hasMoreBefore =
                await visibleMessages.AnyAsync(
                    x => x.Sequence <=
                        request.AfterSequence.Value,
                    cancellationToken);
        }
        else if (request.BeforeSequence.HasValue)
        {
            hasMoreAfter =
                await visibleMessages.AnyAsync(
                    x => x.Sequence >=
                        request.BeforeSequence.Value,
                    cancellationToken);
        }

        var unreadCount =
            await CountUnreadMessagesAsync(
                conversation,
                participant,
                cancellationToken);

        var canSendMessages =
            await CanSendMessagesAsync(
                participant,
                cancellationToken);

        var nowUtc = DateTime.UtcNow;

        var items = orderedMessages
            .Select(message => MessageMapper.Map(
                conversation,
                participant,
                message,
                canSendMessages,
                nowUtc,
                ResolveAvatarUrl))
            .ToArray();

        var response = new MessageListResponse
        {
            ConversationId = conversation.Id,

            Items = items,

            Limit = request.Limit,

            FirstSequence = firstSequence,

            LastSequence = lastSequence,

            HasMoreBefore = hasMoreBefore,

            HasMoreAfter = hasMoreAfter,

            VisibleFromSequence =
                participant.VisibleFromSequence,

            LastReadSequence =
                participant.LastReadSequence,

            LastMessageSequence =
                conversation.LastMessageSequence,

            UnreadCount = unreadCount
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    public async Task<MessageResponse> GetMessageAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);

        ValidateMessageId(messageId);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var response =
            await BuildMessageResponseAsync(
                participant.Conversation,
                participant,
                messageId,
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private async Task<int> CountUnreadMessagesAsync(
        Conversation conversation,
        ConversationParticipant participant,
        CancellationToken cancellationToken)
    {
        return await GetVisibleMessages(
                conversation,
                participant)
            .CountAsync(
                x =>
                    x.Sequence >
                        participant.LastReadSequence &&

                    x.DeletedAt == null &&

                    !(
                        x.SenderUserId ==
                            participant.UserId &&

                        x.SenderType ==
                            participant.Type &&

                        x.SenderBusinessMembershipId ==
                            participant.BusinessMembershipId
                    ),
                cancellationToken);
    }
}