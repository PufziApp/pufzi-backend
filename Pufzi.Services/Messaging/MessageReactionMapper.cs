using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Mapping;

internal static class MessageReactionMapper
{
    public static MessageReactionResponse Map(
        ChatMessageReaction reaction,
        ConversationParticipant participant,
        Func<string?, string?> resolveAvatarUrl)
    {
        ArgumentNullException.ThrowIfNull(reaction);
        ArgumentNullException.ThrowIfNull(participant);
        ArgumentNullException.ThrowIfNull(resolveAvatarUrl);

        var isMine =
            reaction.UserId == participant.UserId &&
            reaction.ParticipantType == participant.Type &&
            reaction.BusinessMembershipId ==
                participant.BusinessMembershipId;

        if (participant.Type == ChatParticipantType.Customer &&
            !isMine)
        {
            throw new UnauthorizedAccessException(
                "Identitatea participantului nu este accesibilă.");
        }

        return new MessageReactionResponse
        {
            Id = reaction.Id,

            MessageId = reaction.ChatMessageId,

            Emoji = reaction.Emoji,

            Participant = new MessageSenderResponse
            {
                UserId = reaction.UserId,

                Type = reaction.ParticipantType.ToString(),

                BusinessMembershipId =
                    reaction.BusinessMembershipId,

                DisplayName =
                    ChatParticipantIdentity.GetDisplayName(
                        reaction.User),

                AvatarUrl = resolveAvatarUrl(
                    reaction.User.ProfileImageBlobName),

                BusinessRole =
                    reaction.BusinessMembership?
                        .Role.ToString()
            },

            IsMine = isMine,

            CreatedAt = reaction.CreatedAt,

            UpdatedAt = reaction.UpdatedAt
        };
    }
}