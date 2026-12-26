using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Mapping;

internal static class ConversationMapper
{
    public static ConversationResponse Map(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage? lastMessage,
        int unreadCount,
        int participantCount,
        bool canSendMessages,
        Func<string?, string?> resolveAvatarUrl)
    {
        return MapCore(
            new ConversationResponse(),
            conversation,
            participant,
            lastMessage,
            unreadCount,
            participantCount,
            canSendMessages,
            resolveAvatarUrl);
    }

    public static ConversationDetailsResponse MapDetails(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage? lastMessage,
        int unreadCount,
        int participantCount,
        bool canSendMessages,
        IReadOnlyCollection<ConversationParticipant> participants,
        Func<string?, string?> resolveAvatarUrl)
    {
        ArgumentNullException.ThrowIfNull(participants);

        var response = MapCore(
            new ConversationDetailsResponse(),
            conversation,
            participant,
            lastMessage,
            unreadCount,
            participantCount,
            canSendMessages,
            resolveAvatarUrl);

        var isCustomer =
            participant.Type == ChatParticipantType.Customer;

        response.BusinessName =
            conversation.Business.Name;

        response.BusinessPhoneNumber =
            conversation.Business.IsPublished &&
            !string.IsNullOrWhiteSpace(
                conversation.Business.PhoneNumber)
                ? conversation.Business.PhoneNumber
                : null;

        response.CanCallBusiness =
            isCustomer &&
            conversation.Type ==
                ConversationType.CustomerBusiness &&
            response.BusinessPhoneNumber is not null;

        response.Participants = participants
            .Where(x =>
                IsActiveParticipant(conversation, x) &&
                (
                    !isCustomer ||
                    x.Id == participant.Id
                ))
            .OrderBy(x => x.Type)
            .ThenBy(x => x.JoinedAt)
            .ThenBy(x => x.Id)
            .Select(x => MapParticipant(
                x,
                resolveAvatarUrl))
            .ToArray();

        return response;
    }

    private static T MapCore<T>(
        T response,
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage? lastMessage,
        int unreadCount,
        int participantCount,
        bool canSendMessages,
        Func<string?, string?> resolveAvatarUrl)
        where T : ConversationResponse
    {
        ArgumentNullException.ThrowIfNull(conversation);
        ArgumentNullException.ThrowIfNull(participant);
        ArgumentNullException.ThrowIfNull(resolveAvatarUrl);

        if (participant.ConversationId != conversation.Id ||
            !participant.IsActive ||
            participant.LeftAt.HasValue)
        {
            throw new InvalidOperationException(
                "Participantul nu aparține conversației active.");
        }

        var isCustomer =
            participant.Type == ChatParticipantType.Customer;

        if (isCustomer &&
            (
                conversation.Type !=
                    ConversationType.CustomerBusiness ||
                conversation.CustomerUserId != participant.UserId ||
                participant.BusinessMembershipId.HasValue
            ))
        {
            throw new InvalidOperationException(
                "Contextul clientului este invalid.");
        }

        if (!isCustomer &&
            (
                participant.Type !=
                    ChatParticipantType.BusinessMember ||
                !participant.BusinessMembershipId.HasValue
            ))
        {
            throw new InvalidOperationException(
                "Contextul participantului este invalid.");
        }

        if (lastMessage is not null &&
            (
                lastMessage.ConversationId != conversation.Id ||
                lastMessage.Sequence <
                    participant.VisibleFromSequence ||
                lastMessage.Sequence >
                    conversation.LastMessageSequence
            ))
        {
            lastMessage = null;
        }

        var displayBusiness =
            isCustomer ||
            conversation.Type == ConversationType.BusinessTeam;

        if (displayBusiness)
        {
            response.DisplayName =
                conversation.Business.Name;

            response.AvatarUrl =
                resolveAvatarUrl(
                    conversation.Business.LogoBlobName);
        }
        else
        {
            var customer = conversation.CustomerUser
                ?? throw new InvalidOperationException(
                    "Datele clientului nu sunt disponibile.");

            response.DisplayName =
                ChatParticipantIdentity.GetDisplayName(customer);

            response.AvatarUrl =
                resolveAvatarUrl(
                    customer.ProfileImageBlobName);
        }

        response.Id = conversation.Id;

        response.Type = conversation.Type.ToString();

        response.BusinessId = conversation.BusinessId;

        response.CustomerUserId =
            conversation.CustomerUserId;

        response.CurrentParticipantId =
            participant.Id;

        response.CurrentParticipantType =
            participant.Type.ToString();

        response.CurrentBusinessMembershipId =
            participant.BusinessMembershipId;

        response.ParticipantCount =
            Math.Max(0, participantCount);

        response.UnreadCount =
            Math.Max(0, unreadCount);

        response.IsMuted = participant.IsMuted;

        response.IsArchived = participant.IsArchived;

        response.CanSendMessages = canSendMessages;

        response.VisibleFromSequence =
            participant.VisibleFromSequence;

        response.LastReadSequence =
            participant.LastReadSequence;

        response.LastMessageSequence =
            conversation.LastMessageSequence;

        response.LastMessage =
            lastMessage is null
                ? null
                : MapLastMessage(
                    conversation,
                    participant,
                    lastMessage);

        response.LastMessageAt =
            response.LastMessage?.CreatedAt;

        response.CreatedAt = conversation.CreatedAt;

        response.UpdatedAt = conversation.UpdatedAt;

        return response;
    }

    private static ConversationLastMessageResponse MapLastMessage(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message)
    {
        var isDeleted = message.DeletedAt.HasValue;

        var hideBusinessIdentity =
            participant.Type == ChatParticipantType.Customer &&
            message.SenderType ==
                ChatParticipantType.BusinessMember;

        var imageCount = 0;
        var documentCount = 0;

        if (!isDeleted)
        {
            foreach (var attachment in message.Attachments)
            {
                if (attachment.ConversationId != conversation.Id ||
                    attachment.ChatMessageId != message.Id ||
                    attachment.Status != ChatAttachmentStatus.Ready ||
                    attachment.DeletedAt.HasValue ||
                    attachment.BlobDeletedAt.HasValue)
                {
                    continue;
                }

                switch (attachment.Type)
                {
                    case ChatAttachmentType.Image:
                        imageCount++;
                        break;

                    case ChatAttachmentType.Document:
                        documentCount++;
                        break;
                }
            }
        }

        return new ConversationLastMessageResponse
        {
            Id = message.Id,

            Sequence = message.Sequence,

            SenderUserId = hideBusinessIdentity
                ? Guid.Empty
                : message.SenderUserId,

            SenderType = message.SenderType.ToString(),

            SenderBusinessMembershipId = hideBusinessIdentity
                ? null
                : message.SenderBusinessMembershipId,

            SenderDisplayName = hideBusinessIdentity
                ? conversation.Business.Name
                : ChatParticipantIdentity.GetDisplayName(
                    message.SenderUser),

            ContentPreview =
                ChatMessagePreview.Create(message),

            IsMine =
                ChatParticipantIdentity.IsOwnMessage(
                    message,
                    participant),

            HasAttachments =
                imageCount > 0 || documentCount > 0,

            ImageCount = imageCount,

            DocumentCount = documentCount,

            IsEdited = message.EditedAt.HasValue,

            IsDeleted = isDeleted,

            CreatedAt = message.CreatedAt,

            Version = message.Version
        };
    }

    private static ConversationParticipantResponse MapParticipant(
        ConversationParticipant participant,
        Func<string?, string?> resolveAvatarUrl)
    {
        return new ConversationParticipantResponse
        {
            Id = participant.Id,

            UserId = participant.UserId,

            Type = participant.Type.ToString(),

            BusinessMembershipId =
                participant.BusinessMembershipId,

            DisplayName =
                ChatParticipantIdentity.GetDisplayName(
                    participant.User),

            AvatarUrl =
                resolveAvatarUrl(
                    participant.User.ProfileImageBlobName),

            BusinessRole =
                participant.BusinessMembership?.Role.ToString(),

            IsActive = participant.IsActive,

            JoinedAt = participant.JoinedAt
        };
    }

    private static bool IsActiveParticipant(
        Conversation conversation,
        ConversationParticipant participant)
    {
        if (participant.ConversationId != conversation.Id ||
            !participant.IsActive ||
            participant.LeftAt.HasValue ||
            !participant.User.IsActive ||
            !participant.User.EmailConfirmed)
        {
            return false;
        }

        if (participant.Type == ChatParticipantType.Customer)
        {
            return conversation.Type ==
                       ConversationType.CustomerBusiness &&
                   conversation.CustomerUserId ==
                       participant.UserId &&
                   participant.BusinessMembershipId is null;
        }

        if (participant.Type !=
            ChatParticipantType.BusinessMember)
        {
            return false;
        }

        var membership = participant.BusinessMembership;

        return membership is not null &&
               membership.Id ==
                   participant.BusinessMembershipId &&
               membership.UserId ==
                   participant.UserId &&
               membership.BusinessId ==
                   conversation.BusinessId &&
               membership.IsActive &&
               membership.RemovedAt is null &&
               (
                   membership.Role == BusinessRole.Owner ||
                   membership.Role == BusinessRole.Receptionist ||
                   membership.Role == BusinessRole.Groomer
               );
    }
}