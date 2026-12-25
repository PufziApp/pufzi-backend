using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Common;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Mapping;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageReactionService
{
    public async Task<MessageReactionListResponse>
        GetReactionsAsync(
            ChatActorContext actor,
            Guid conversationId,
            Guid messageId,
            GetMessageReactionsRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateIdentifiers(
            conversationId,
            messageId);

        ValidateReactionPagination(request);

        var emoji = request.Emoji is null
            ? null
            : MessageReactionPolicy.NormalizeEmoji(
                request.Emoji);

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

        var message =
            await _dbContext.ChatMessages
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x =>
                        x.Id == messageId &&
                        x.ConversationId == conversationId &&
                        x.Sequence >=
                            participant.VisibleFromSequence &&
                        x.Sequence <=
                            participant.Conversation
                                .LastMessageSequence,
                    cancellationToken);

        if (message is null)
        {
            throw new KeyNotFoundException(
                "Mesajul nu a fost găsit.");
        }

        IReadOnlyList<MessageReactionSummaryResponse> summary =
            Array.Empty<MessageReactionSummaryResponse>();

        IReadOnlyList<MessageReactionResponse> items =
            Array.Empty<MessageReactionResponse>();

        var totalCount = 0;

        if (!message.DeletedAt.HasValue)
        {
            summary =
                await GetReactionSummaryAsync(
                    message.Id,
                    participant,
                    cancellationToken);

            var query = GetMessageReactions(message.Id);

            if (participant.Type ==
                ChatParticipantType.Customer)
            {
                query = query.Where(x =>
                    x.UserId == participant.UserId &&
                    x.ParticipantType == participant.Type &&
                    x.BusinessMembershipId ==
                        participant.BusinessMembershipId);
            }

            if (emoji is not null)
            {
                query = query.Where(x =>
                    x.Emoji == emoji);
            }

            totalCount =
                await query.CountAsync(
                    cancellationToken);

            var skip = checked(
                (request.Page - 1) * request.PageSize);

            if (skip < totalCount)
            {
                var reactions =
                    await query
                        .Include(x => x.User)
                        .Include(x => x.BusinessMembership)
                        .OrderByDescending(x => x.UpdatedAt)
                        .ThenBy(x => x.Id)
                        .Skip(skip)
                        .Take(request.PageSize)
                        .ToListAsync(cancellationToken);

                items = reactions
                    .Select(x =>
                        MessageReactionMapper.Map(
                            x,
                            participant,
                            ResolveAvatarUrl))
                    .ToArray();
            }
        }

        var pagedResponse =
            new PagedResponse<MessageReactionResponse>
            {
                Items = items,

                Page = request.Page,

                PageSize = request.PageSize,

                TotalCount = totalCount
            };

        var response = new MessageReactionListResponse
        {
            ConversationId = conversationId,

            MessageId = messageId,

            Items = items,

            Summary = summary,

            Page = pagedResponse.Page,

            PageSize = pagedResponse.PageSize,

            TotalCount = pagedResponse.TotalCount,

            TotalPages = pagedResponse.TotalPages,

            HasNextPage = pagedResponse.HasNextPage,

            HasPreviousPage =
                pagedResponse.HasPreviousPage
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private static void ValidateReactionPagination(
        GetMessageReactionsRequest request)
    {
        if (request.Page is < 1 or > 1000000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.Page),
                "Numărul paginii este invalid.");
        }

        if (request.PageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.PageSize),
                "Dimensiunea paginii este invalidă.");
        }
    }
}