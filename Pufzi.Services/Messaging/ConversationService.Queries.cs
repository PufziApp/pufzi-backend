using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Mapping;

namespace Pufzi.Services.Messaging;

public sealed partial class ConversationService
{
    public async Task<ConversationListResponse> GetConversationsAsync(
        ChatActorContext actor,
        GetConversationsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateConversationListRequest(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var participants =
            await GetAccessibleParticipantsQueryAsync(
                actor,
                cancellationToken);

        participants = participants.Where(
            x => x.IsArchived == request.IsArchived);

        if (request.MutedOnly)
        {
            participants = participants.Where(
                x => x.IsMuted);
        }

        var search = request.Search?.Trim();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = CreateConversationSearchPattern(search);

            if (actor.BusinessId.HasValue)
            {
                participants = participants.Where(x =>
                    (
                        x.Conversation.Type ==
                            ConversationType.BusinessTeam &&
                        EF.Functions.ILike(
                            x.Conversation.Business.Name,
                            pattern,
                            "\\")
                    ) ||
                    (
                        x.Conversation.Type ==
                            ConversationType.CustomerBusiness &&
                        x.Conversation.CustomerUser != null &&
                        EF.Functions.ILike(
                            x.Conversation.CustomerUser.FirstName +
                            " " +
                            x.Conversation.CustomerUser.LastName,
                            pattern,
                            "\\")
                    ));
            }
            else
            {
                participants = participants.Where(x =>
                    EF.Functions.ILike(
                        x.Conversation.Business.Name,
                        pattern,
                        "\\"));
            }
        }

        var query = participants.Select(participant => new
        {
            Participant = participant,

            Conversation = participant.Conversation,

            UnreadCount = _dbContext.ChatMessages.Count(message =>
                message.ConversationId ==
                    participant.ConversationId &&
                message.Sequence >=
                    participant.VisibleFromSequence &&
                message.Sequence >
                    participant.LastReadSequence &&
                message.Sequence <=
                    participant.Conversation.LastMessageSequence &&
                message.DeletedAt == null &&
                !(
                    message.SenderUserId == participant.UserId &&
                    message.SenderType == participant.Type &&
                    message.SenderBusinessMembershipId ==
                        participant.BusinessMembershipId
                )),

            LastMessageId = _dbContext.ChatMessages
                .Where(message =>
                    message.ConversationId ==
                        participant.ConversationId &&
                    message.Sequence >=
                        participant.VisibleFromSequence &&
                    message.Sequence <=
                        participant.Conversation.LastMessageSequence)
                .OrderByDescending(message => message.Sequence)
                .Select(message => (Guid?)message.Id)
                .FirstOrDefault(),

            LastVisibleMessageAt = _dbContext.ChatMessages
                .Where(message =>
                    message.ConversationId ==
                        participant.ConversationId &&
                    message.Sequence >=
                        participant.VisibleFromSequence &&
                    message.Sequence <=
                        participant.Conversation.LastMessageSequence)
                .OrderByDescending(message => message.Sequence)
                .Select(message => (DateTime?)message.CreatedAt)
                .FirstOrDefault()
        });

        if (request.UnreadOnly)
        {
            query = query.Where(x => x.UnreadCount > 0);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var pageItems = await query
            .OrderByDescending(x =>
                x.LastVisibleMessageAt ??
                x.Participant.JoinedAt)
            .ThenByDescending(x => x.Conversation.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)request.PageSize);

        if (pageItems.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);

            return new ConversationListResponse
            {
                Page = request.Page,
                PageSize = request.PageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                HasNextPage = false,
                HasPreviousPage = request.Page > 1
            };
        }

        var conversationIds = pageItems
            .Select(x => x.Conversation.Id)
            .ToArray();

        var lastMessageIds = pageItems
            .Where(x => x.LastMessageId.HasValue)
            .Select(x => x.LastMessageId!.Value)
            .Distinct()
            .ToArray();

        var conversations = await _dbContext.Conversations
            .AsNoTracking()
            .Include(x => x.Business)
            .Include(x => x.CustomerUser)
            .Where(x => conversationIds.Contains(x.Id))
            .ToDictionaryAsync(
                x => x.Id,
                cancellationToken);

        var lastMessages = await _dbContext.ChatMessages
            .AsNoTracking()
            .Include(x => x.SenderUser)
            .Include(x => x.Attachments)
            .Where(x => lastMessageIds.Contains(x.Id))
            .ToDictionaryAsync(
                x => x.Id,
                cancellationToken);

        var participantCounts =
            await GetConversationParticipantCountsAsync(
                conversationIds,
                cancellationToken);

        var items = new List<ConversationResponse>(
            pageItems.Count);

        foreach (var item in pageItems)
        {
            var conversation =
                conversations[item.Conversation.Id];

            ChatMessage? lastMessage = null;

            if (item.LastMessageId.HasValue)
            {
                lastMessages.TryGetValue(
                    item.LastMessageId.Value,
                    out lastMessage);
            }

            var participantCount =
                participantCounts.GetValueOrDefault(
                    conversation.Id);

            items.Add(
                ConversationMapper.Map(
                    conversation,
                    item.Participant,
                    lastMessage,
                    item.UnreadCount,
                    participantCount,
                    participantCount > 1,
                    ResolveAvatarUrl));
        }

        await transaction.CommitAsync(cancellationToken);

        return new ConversationListResponse
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            TotalPages = totalPages,
            HasNextPage = request.Page < totalPages,
            HasPreviousPage = request.Page > 1
        };
    }

    public async Task<ConversationDetailsResponse> GetConversationAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var participant =
            await _chatAccessService.RequireConversationAccessAsync(
                actor,
                conversationId,
                cancellationToken);

        var conversation = await _dbContext.Conversations
            .AsNoTracking()
            .Include(x => x.Business)
            .Include(x => x.CustomerUser)
            .SingleAsync(
                x => x.Id == conversationId,
                cancellationToken);

        var visibleMessages = _dbContext.ChatMessages
            .AsNoTracking()
            .Where(x =>
                x.ConversationId == conversationId &&
                x.Sequence >= participant.VisibleFromSequence &&
                x.Sequence <= conversation.LastMessageSequence);

        var lastMessage = await visibleMessages
            .Include(x => x.SenderUser)
            .Include(x => x.Attachments)
            .OrderByDescending(x => x.Sequence)
            .FirstOrDefaultAsync(cancellationToken);

        var unreadCount = await visibleMessages
            .CountAsync(
                x =>
                    x.Sequence > participant.LastReadSequence &&
                    x.DeletedAt == null &&
                    !(
                        x.SenderUserId == participant.UserId &&
                        x.SenderType == participant.Type &&
                        x.SenderBusinessMembershipId ==
                            participant.BusinessMembershipId
                    ),
                cancellationToken);

        var activeParticipantsQuery =
            GetActiveParticipants(conversationId)
                .AsNoTracking();

        var participantCount =
            await activeParticipantsQuery.CountAsync(
                cancellationToken);

        if (participant.Type == ChatParticipantType.Customer)
        {
            activeParticipantsQuery =
                activeParticipantsQuery.Where(
                    x => x.Id == participant.Id);
        }

        var activeParticipants = await activeParticipantsQuery
            .Include(x => x.User)
            .Include(x => x.BusinessMembership)
            .ToListAsync(cancellationToken);

        var response = ConversationMapper.MapDetails(
            conversation,
            participant,
            lastMessage,
            unreadCount,
            participantCount,
            participantCount > 1,
            activeParticipants,
            ResolveAvatarUrl);

        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    private async Task<IQueryable<ConversationParticipant>> GetAccessibleParticipantsQueryAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken)
    {
        await RequireActiveSessionAsync(
            actor,
            cancellationToken);

        var query = _dbContext.ConversationParticipants
            .AsNoTracking()
            .Where(x =>
                x.UserId == actor.UserId &&
                x.IsActive &&
                x.LeftAt == null &&
                x.User.IsActive &&
                x.User.EmailConfirmed);

        if (!actor.BusinessId.HasValue)
        {
            return query.Where(x =>
                x.Type == ChatParticipantType.Customer &&
                x.BusinessMembershipId == null &&
                x.Conversation.Type ==
                    ConversationType.CustomerBusiness &&
                x.Conversation.CustomerUserId == actor.UserId);
        }

        var membership =
            await _chatAccessService.RequireBusinessMembershipAsync(
                actor,
                cancellationToken);

        return query.Where(x =>
            x.Type == ChatParticipantType.BusinessMember &&
            x.BusinessMembershipId == membership.Id &&
            x.Conversation.BusinessId == membership.BusinessId &&
            (
                x.Conversation.Type ==
                    ConversationType.CustomerBusiness ||
                x.Conversation.Type ==
                    ConversationType.BusinessTeam
            ) &&
            x.BusinessMembership != null &&
            x.BusinessMembership.IsActive &&
            x.BusinessMembership.RemovedAt == null &&
            x.BusinessMembership.UserId == actor.UserId &&
            x.BusinessMembership.BusinessId ==
                membership.BusinessId &&
            (
                x.BusinessMembership.Role == BusinessRole.Owner ||
                x.BusinessMembership.Role == BusinessRole.Receptionist ||
                x.BusinessMembership.Role == BusinessRole.Groomer
            ));
    }

    private async Task<Dictionary<Guid, int>> GetConversationParticipantCountsAsync(
        Guid[] conversationIds,
        CancellationToken cancellationToken)
    {
        return await GetActiveParticipants()
            .AsNoTracking()
            .Where(x =>
                conversationIds.Contains(x.ConversationId))
            .GroupBy(x => x.ConversationId)
            .Select(group => new
            {
                ConversationId = group.Key,
                Count = group.Count()
            })
            .ToDictionaryAsync(
                x => x.ConversationId,
                x => x.Count,
                cancellationToken);
    }

    private static void ValidateConversationListRequest(
        GetConversationsRequest request)
    {
        if (request.Page < 1 ||
            request.Page > 1_000_000)
        {
            throw new ArgumentException(
                "Numărul paginii este invalid.",
                nameof(request));
        }

        if (request.PageSize < 1 ||
            request.PageSize > 100)
        {
            throw new ArgumentException(
                "Dimensiunea paginii trebuie să fie între 1 și 100.",
                nameof(request));
        }

        if (request.Search is { Length: > 100 })
        {
            throw new ArgumentException(
                "Textul de căutare depășește lungimea maximă permisă.",
                nameof(request));
        }
    }

    private static string CreateConversationSearchPattern(
        string search)
    {
        var escapedSearch = search
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");

        return $"%{escapedSearch}%";
    }
}