using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Mapping;

internal static class MessageMapper
{
    public static MessageResponse Map(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message,
        bool canSendMessages,
        DateTime nowUtc,
        Func<string?, string?> resolveAvatarUrl)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        ArgumentNullException.ThrowIfNull(participant);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(resolveAvatarUrl);

        ValidateMappingContext(
            conversation,
            participant,
            message);

        var isMine =
            ChatParticipantIdentity.IsOwnMessage(
                message,
                participant);

        var isDeleted =
            message.DeletedAt.HasValue;

        var hasText =
            !string.IsNullOrWhiteSpace(message.Content);

        DateTime? editableUntil =
            isMine && !isDeleted && hasText
                ? MessageMutationPolicy.GetEditableUntil(message.CreatedAt)
                : null;

        DateTime? deletableUntil =
            isMine && !isDeleted
                ? MessageMutationPolicy.GetDeletableUntil(message.CreatedAt)
                : null;

        var canEdit =
            editableUntil.HasValue &&
            nowUtc < editableUntil.Value;

        var canDelete =
            deletableUntil.HasValue &&
            nowUtc < deletableUntil.Value;

        return new MessageResponse
        {
            Id = message.Id,

            ConversationId = message.ConversationId,

            ClientMessageId = isMine
                ? message.ClientMessageId
                : Guid.Empty,

            Sequence = message.Sequence,

            Version = message.Version,

            Sender = MapSender(
                conversation,
                participant,
                message,
                resolveAvatarUrl),

            Content = isDeleted
                ? null
                : message.Content,

            ReplyTo = isDeleted
                ? null
                : MapReply(
                    conversation,
                    participant,
                    message),

            Attachments = isDeleted
                ? Array.Empty<MessageAttachmentResponse>()
                : MapAttachments(message),

            Reactions = isDeleted
                ? Array.Empty<MessageReactionSummaryResponse>()
                : MapReactions(message, participant),

            IsMine = isMine,

            IsEdited = message.EditedAt.HasValue,

            IsDeleted = isDeleted,

            CanEdit = canEdit,

            CanDelete = canDelete,

            CanReply =
                !isDeleted && canSendMessages,

            CanReact = !isDeleted,

            CreatedAt = message.CreatedAt,

            EditedAt = message.EditedAt,

            DeletedAt = message.DeletedAt,

            EditableUntil = editableUntil,

            DeletableUntil = deletableUntil
        };
    }

    private static void ValidateMappingContext(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message)
    {
        if (participant.ConversationId != conversation.Id ||
            !participant.IsActive ||
            participant.LeftAt.HasValue)
        {
            throw new UnauthorizedAccessException(
                "Participantul nu are acces la conversație.");
        }

        if (participant.Type == ChatParticipantType.Customer)
        {
            if (conversation.Type !=
                    ConversationType.CustomerBusiness ||
                conversation.CustomerUserId !=
                    participant.UserId ||
                participant.BusinessMembershipId.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Contextul clientului este invalid.");
            }
        }
        else if (participant.Type ==
                 ChatParticipantType.BusinessMember)
        {
            if (!participant.BusinessMembershipId.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Contextul angajatului este invalid.");
            }
        }
        else
        {
            throw new UnauthorizedAccessException(
                "Tipul participantului este invalid.");
        }

        if (!IsVisibleMessage(
                conversation,
                participant,
                message))
        {
            throw new KeyNotFoundException(
                "Mesajul nu a fost găsit.");
        }
    }

    private static bool IsVisibleMessage(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message)
    {
        return message.ConversationId == conversation.Id &&
               message.Sequence >=
                   participant.VisibleFromSequence &&
               message.Sequence <=
                   conversation.LastMessageSequence;
    }

    private static MessageSenderResponse MapSender(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message,
        Func<string?, string?> resolveAvatarUrl)
    {
        if (ShouldHideBusinessMemberIdentity(
                participant,
                message))
        {
            return new MessageSenderResponse
            {
                UserId = Guid.Empty,

                Type = message.SenderType.ToString(),

                BusinessMembershipId = null,

                DisplayName = conversation.Business.Name,

                AvatarUrl = resolveAvatarUrl(
                    conversation.Business.LogoBlobName),

                BusinessRole = null
            };
        }

        return new MessageSenderResponse
        {
            UserId = message.SenderUserId,

            Type = message.SenderType.ToString(),

            BusinessMembershipId =
                message.SenderBusinessMembershipId,

            DisplayName =
                ChatParticipantIdentity.GetDisplayName(
                    message.SenderUser),

            AvatarUrl = resolveAvatarUrl(
                message.SenderUser.ProfileImageBlobName),

            BusinessRole =
                message.SenderBusinessMembership?
                    .Role.ToString()
        };
    }

    private static bool ShouldHideBusinessMemberIdentity(
        ConversationParticipant participant,
        ChatMessage message)
    {
        return participant.Type ==
                   ChatParticipantType.Customer &&
               message.SenderType ==
                   ChatParticipantType.BusinessMember;
    }

    private static string GetSenderDisplayName(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message)
    {
        if (ShouldHideBusinessMemberIdentity(
                participant,
                message))
        {
            return conversation.Business.Name;
        }

        return ChatParticipantIdentity.GetDisplayName(
            message.SenderUser);
    }

    private static MessageReplyResponse? MapReply(
        Conversation conversation,
        ConversationParticipant participant,
        ChatMessage message)
    {
        var reply = message.ReplyToMessage;

        if (reply is null ||
            message.ReplyToMessageId != reply.Id ||
            reply.Sequence >= message.Sequence ||
            !IsVisibleMessage(
                conversation,
                participant,
                reply))
        {
            return null;
        }

        var isDeleted = reply.DeletedAt.HasValue;

        var attachments = isDeleted
            ? Array.Empty<ChatMessageAttachment>()
            : GetAvailableAttachments(reply);

        var imageCount = attachments.Count(
            x => x.Type == ChatAttachmentType.Image);

        var documentCount = attachments.Count(
            x => x.Type == ChatAttachmentType.Document);

        return new MessageReplyResponse
        {
            Id = reply.Id,

            Sequence = reply.Sequence,

            SenderDisplayName = GetSenderDisplayName(
                conversation,
                participant,
                reply),

            ContentPreview = isDeleted
                ? null
                : ChatMessagePreview.Create(reply),

            HasAttachments = attachments.Length > 0,

            ImageCount = imageCount,

            DocumentCount = documentCount,

            IsDeleted = isDeleted,

            IsMine =
                ChatParticipantIdentity.IsOwnMessage(
                    reply,
                    participant)
        };
    }

    private static ChatMessageAttachment[]
        GetAvailableAttachments(ChatMessage message)
    {
        if (message.DeletedAt.HasValue)
        {
            return Array.Empty<ChatMessageAttachment>();
        }

        return message.Attachments
            .Where(x =>
                x.ConversationId == message.ConversationId &&
                x.ChatMessageId == message.Id &&
                x.Status == ChatAttachmentStatus.Ready &&
                x.DeletedAt == null &&
                x.BlobDeletedAt == null &&
                x.UploadedAt.HasValue &&
                x.ValidatedAt.HasValue)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .ToArray();
    }

    private static IReadOnlyList<MessageAttachmentResponse>
        MapAttachments(ChatMessage message)
    {
        return GetAvailableAttachments(message)
            .Select(x => new MessageAttachmentResponse
            {
                Id = x.Id,

                Type = x.Type.ToString(),

                OriginalFileName = x.OriginalFileName,

                ContentType = x.ContentType,

                SizeBytes = x.SizeBytes,

                DownloadUrl =
                    $"/api/messaging/conversations/" +
                    $"{message.ConversationId:D}/attachments/" +
                    $"{x.Id:D}/download",

                UploadedAt = x.UploadedAt!.Value
            })
            .ToArray();
    }

    private static IReadOnlyList<MessageReactionSummaryResponse>
        MapReactions(
            ChatMessage message,
            ConversationParticipant participant)
    {
        return message.Reactions
            .Where(x =>
                x.ChatMessageId == message.Id &&
                !string.IsNullOrWhiteSpace(x.Emoji))
            .GroupBy(
                x => x.Emoji,
                StringComparer.Ordinal)
            .Select(group =>
                new MessageReactionSummaryResponse
                {
                    Emoji = group.Key,

                    Count = group.Count(),

                    IsMine = group.Any(x =>
                        x.UserId == participant.UserId &&
                        x.ParticipantType == participant.Type &&
                        x.BusinessMembershipId ==
                            participant.BusinessMembershipId)
                })
            .OrderByDescending(x => x.Count)
            .ThenBy(
                x => x.Emoji,
                StringComparer.Ordinal)
            .ToArray();
    }
}