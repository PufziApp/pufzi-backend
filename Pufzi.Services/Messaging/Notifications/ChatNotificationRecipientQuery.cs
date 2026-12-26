using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Notifications;

internal static class ChatNotificationRecipientQuery
{
    public static IQueryable<Guid> GetEligibleUserIds(
        PufziDbContext dbContext,
        ChatNotificationPayload payload,
        Guid businessId,
        DateTime nowUtc)
    {
        if (payload.ExpiresAtUtc <= nowUtc)
        {
            return dbContext.ConversationParticipants
                .Where(x => false)
                .Select(x => x.UserId);
        }

        return dbContext.ConversationParticipants
            .AsNoTracking()
            .Where(x =>
                x.ConversationId ==
                    payload.ConversationId &&

                x.Conversation.BusinessId ==
                    businessId &&

                x.IsActive &&
                x.LeftAt == null &&
                !x.IsMuted &&

                x.User.IsActive &&
                x.User.EmailConfirmed &&

                x.JoinedAt <=
                    payload.MessageCreatedAtUtc &&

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

                        x.BusinessMembershipId != null &&

                        x.BusinessMembership != null &&

                        x.BusinessMembership.IsActive &&

                        x.BusinessMembership.RemovedAt == null &&

                        x.BusinessMembership.UserId ==
                            x.UserId &&

                        x.BusinessMembership.BusinessId ==
                            businessId &&

                        (
                            x.BusinessMembership.Role ==
                                BusinessRole.Owner ||

                            x.BusinessMembership.Role ==
                                BusinessRole.Receptionist ||

                            x.BusinessMembership.Role ==
                                BusinessRole.Groomer
                        ) &&

                        (
                            x.Conversation.Type ==
                                ConversationType.CustomerBusiness ||

                            x.Conversation.Type ==
                                ConversationType.BusinessTeam
                        )
                    )
                ) &&

                dbContext.ChatMessages.Any(message =>
                    message.Id ==
                        payload.ChatMessageId &&

                    message.ConversationId ==
                        x.ConversationId &&

                    message.CreatedAt ==
                        payload.MessageCreatedAtUtc &&

                    message.DeletedAt == null &&

                    message.SenderUserId !=
                        x.UserId &&

                    message.Sequence >=
                        x.VisibleFromSequence &&

                    message.Sequence >
                        x.LastReadSequence))
            .Select(x => x.UserId)
            .Distinct();
    }

    public static async Task<bool>
        IsNotificationEligibleAsync(
            PufziDbContext dbContext,
            Notification notification,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
    {
        if (notification.Type !=
                NotificationType.ChatMessageReceived)
        {
            return false;
        }

        if (!notification.BusinessId.HasValue ||
            notification.BusinessId == Guid.Empty)
        {
            return false;
        }

        if (!ChatNotificationPayload.TryRead(
                notification.DataJson,
                out var payload))
        {
            return false;
        }

        return await GetEligibleUserIds(
                dbContext,
                payload,
                notification.BusinessId.Value,
                nowUtc)
            .AnyAsync(
                userId => userId == notification.UserId,
                cancellationToken);
    }
}