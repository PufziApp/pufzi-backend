using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatReadStateService
{
    public async Task<UnreadMessageCountResponse>
        GetUnreadCountAsync(
            ChatActorContext actor,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.UserId == Guid.Empty ||
            actor.SessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare este invalidă.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var isSessionActive =
            await _authSessionValidator.IsActiveAsync(
                actor.UserId,
                actor.SessionId,
                cancellationToken);

        if (!isSessionActive)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare nu mai este activă.");
        }

        var participants = GetActiveParticipants()
            .Where(x => x.UserId == actor.UserId);

        if (actor.BusinessId.HasValue)
        {
            var membership =
                await _chatAccessService
                    .RequireBusinessMembershipAsync(
                        actor,
                        cancellationToken);

            participants = participants.Where(x =>
                x.Type ==
                    ChatParticipantType.BusinessMember &&

                x.BusinessMembershipId ==
                    membership.Id &&

                x.Conversation.BusinessId ==
                    membership.BusinessId &&

                (
                    x.Conversation.Type ==
                        ConversationType.CustomerBusiness ||

                    x.Conversation.Type ==
                        ConversationType.BusinessTeam
                ));
        }
        else
        {
            participants = participants.Where(x =>
                x.Type ==
                    ChatParticipantType.Customer &&

                x.BusinessMembershipId == null &&

                x.Conversation.Type ==
                    ConversationType.CustomerBusiness &&

                x.Conversation.CustomerUserId ==
                    actor.UserId);
        }

        var conversationCounts =
            participants.Select(participant => new
            {
                participant.ConversationId,

                ConversationType =
                    participant.Conversation.Type,

                participant.IsArchived,

                UnreadCount =
                    _dbContext.ChatMessages.Count(message =>
                        message.ConversationId ==
                            participant.ConversationId &&

                        message.Sequence >=
                            participant.VisibleFromSequence &&

                        message.Sequence <=
                            participant.Conversation
                                .LastMessageSequence &&

                        message.Sequence >
                            participant.LastReadSequence &&

                        message.DeletedAt == null &&

                        !(
                            message.SenderUserId ==
                                participant.UserId &&

                            message.SenderType ==
                                participant.Type &&

                            message.SenderBusinessMembershipId ==
                                participant.BusinessMembershipId
                        ))
            });

        var totals = await conversationCounts
            .Where(x => x.UnreadCount > 0)
            .GroupBy(x => new
            {
                x.ConversationType,
                x.IsArchived
            })
            .Select(group => new
            {
                group.Key.ConversationType,

                group.Key.IsArchived,

                UnreadCount =
                    group.Sum(x => x.UnreadCount),

                ConversationCount =
                    group.Count()
            })
            .ToListAsync(cancellationToken);

        var response = new UnreadMessageCountResponse
        {
            TotalUnreadCount =
                totals.Sum(x => x.UnreadCount),

            UnreadConversationCount =
                totals.Sum(x => x.ConversationCount),

            CustomerBusinessUnreadCount =
                totals
                    .Where(x =>
                        x.ConversationType ==
                            ConversationType.CustomerBusiness)
                    .Sum(x => x.UnreadCount),

            BusinessTeamUnreadCount =
                totals
                    .Where(x =>
                        x.ConversationType ==
                            ConversationType.BusinessTeam)
                    .Sum(x => x.UnreadCount),

            ArchivedUnreadCount =
                totals
                    .Where(x => x.IsArchived)
                    .Sum(x => x.UnreadCount),

            CalculatedAt = DateTime.UtcNow
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }
}