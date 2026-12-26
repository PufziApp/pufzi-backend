using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Mapping;

internal static class ChatParticipantIdentity
{
    public static bool IsOwnMessage(
        ChatMessage message,
        ConversationParticipant participant)
    {
        return message.ConversationId ==
                   participant.ConversationId &&
               message.SenderUserId ==
                   participant.UserId &&
               message.SenderType ==
                   participant.Type &&
               message.SenderBusinessMembershipId ==
                   participant.BusinessMembershipId;
    }

    public static string GetDisplayName(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return $"{user.FirstName} {user.LastName}".Trim();
    }
}