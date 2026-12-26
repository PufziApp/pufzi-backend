using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    private const int MaxMessageLength = 4000;

    private static int MaxAttachmentsPerMessage =>
        ChatAttachmentPolicy.MaxAttachmentsPerMessage;

    private static long MaxImageSizeBytes =>
        ChatAttachmentPolicy.MaxImageSizeBytes;

    private static long MaxDocumentSizeBytes =>
        ChatAttachmentPolicy.MaxDocumentSizeBytes;

    private static long MaxTotalAttachmentSizeBytes =>
        ChatAttachmentPolicy.MaxTotalMessageSizeBytes;

    private static void ValidateConversationId(
        Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }
    }

    private static void ValidateMessageId(Guid messageId)
    {
        if (messageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului este invalid.",
                nameof(messageId));
        }
    }

    private static string? NormalizeMessageContent(
        string? content)
    {
        if (content is null)
        {
            return null;
        }

        if (content.Length > MaxMessageLength)
        {
            throw new ArgumentException(
                $"Mesajul nu poate depăși " +
                $"{MaxMessageLength} de unități UTF-16.");
        }

        ValidateMessageCharacters(content);

        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        return content.Trim();
    }

    private static void ValidateMessageCharacters(
        string content)
    {
        for (var index = 0;
             index < content.Length;
             index++)
        {
            var character = content[index];

            if (char.IsControl(character) &&
                character != '\n' &&
                character != '\r' &&
                character != '\t')
            {
                throw new ArgumentException(
                    "Mesajul conține caractere de control nepermise.");
            }

            if (char.IsHighSurrogate(character))
            {
                if (index + 1 >= content.Length ||
                    !char.IsLowSurrogate(content[index + 1]))
                {
                    throw new ArgumentException(
                        "Mesajul conține caractere Unicode invalide.");
                }

                index++;

                continue;
            }

            if (char.IsLowSurrogate(character))
            {
                throw new ArgumentException(
                    "Mesajul conține caractere Unicode invalide.");
            }
        }
    }

    private static string? ValidateSendMessageRequest(
        SendMessageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ClientMessageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului generat de client " +
                "este obligatoriu.");
        }

        if (request.ReplyToMessageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului la care " +
                "se răspunde este invalid.");
        }

        if (request.AttachmentIds is null)
        {
            throw new ArgumentException(
                "Lista atașamentelor este obligatorie.");
        }

        if (request.AttachmentIds.Count >
            MaxAttachmentsPerMessage)
        {
            throw new ArgumentException(
                $"Un mesaj poate conține maximum " +
                $"{MaxAttachmentsPerMessage} atașamente.");
        }

        if (request.AttachmentIds.Any(
                x => x == Guid.Empty))
        {
            throw new ArgumentException(
                "Lista conține identificatori " +
                "de atașamente invalizi.");
        }

        if (request.AttachmentIds.Distinct().Count() !=
            request.AttachmentIds.Count)
        {
            throw new ArgumentException(
                "Lista conține atașamente duplicate.");
        }

        var content = NormalizeMessageContent(
            request.Content);

        if (content is null &&
            request.AttachmentIds.Count == 0)
        {
            throw new ArgumentException(
                "Mesajul trebuie să conțină text " +
                "sau cel puțin un atașament.");
        }

        return content;
    }

    private static void ValidateGetMessagesRequest(
        GetMessagesRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Limit < 1 ||
            request.Limit > 100)
        {
            throw new ArgumentException(
                "Limita trebuie să fie între 1 și 100.");
        }

        if (request.BeforeSequence.HasValue &&
            request.AfterSequence.HasValue)
        {
            throw new ArgumentException(
                "BeforeSequence și AfterSequence " +
                "nu pot fi utilizate simultan.");
        }

        if (request.BeforeSequence.HasValue &&
            request.BeforeSequence.Value < 1)
        {
            throw new ArgumentException(
                "BeforeSequence trebuie să fie pozitiv.");
        }

        if (request.AfterSequence.HasValue &&
            request.AfterSequence.Value < 0)
        {
            throw new ArgumentException(
                "AfterSequence nu poate fi negativ.");
        }
    }

    private async Task ValidateReplyAsync(
        Conversation conversation,
        ConversationParticipant participant,
        Guid? replyToMessageId,
        CancellationToken cancellationToken)
    {
        if (!replyToMessageId.HasValue)
        {
            return;
        }

        ValidateMessageId(replyToMessageId.Value);

        var replyExists = await GetVisibleMessages(
                conversation,
                participant)
            .AnyAsync(
                x =>
                    x.Id == replyToMessageId.Value &&
                    x.DeletedAt == null,
                cancellationToken);

        if (!replyExists)
        {
            throw new KeyNotFoundException(
                "Mesajul la care se răspunde " +
                "nu este disponibil.");
        }
    }

    private async Task<List<ChatMessageAttachment>>
    GetValidatedAttachmentsAsync(
        Conversation conversation,
        ConversationParticipant participant,
        IReadOnlyCollection<Guid> attachmentIds,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (attachmentIds.Count == 0)
        {
            return new List<ChatMessageAttachment>();
        }

        if (attachmentIds.Count >
            MaxAttachmentsPerMessage)
        {
            throw new ArgumentException(
                $"Un mesaj poate conține maximum " +
                $"{MaxAttachmentsPerMessage} atașamente.");
        }

        var attachments =
            await _dbContext.ChatMessageAttachments
                .FromSqlInterpolated(
                    $"""
                SELECT *
                FROM "ChatMessageAttachments"
                WHERE "ConversationId" = {conversation.Id}
                  AND "Id" = ANY({attachmentIds.ToArray()})
                ORDER BY "Id"
                FOR UPDATE
                """)
                .AsTracking()
                .ToListAsync(cancellationToken);

        if (attachments.Count != attachmentIds.Count)
        {
            throw new KeyNotFoundException(
                "Unul sau mai multe atașamente " +
                "nu sunt disponibile.");
        }

        nowUtc = DateTime.UtcNow;

        long totalSizeBytes = 0;

        foreach (var attachment in attachments)
        {
            if (attachment.ConversationId !=
                    conversation.Id ||
                attachment.UploadedByUserId !=
                    participant.UserId ||
                attachment.UploadedByType !=
                    participant.Type ||
                attachment.UploadedByBusinessMembershipId !=
                    participant.BusinessMembershipId ||
                attachment.CreatedAt < participant.JoinedAt)
            {
                throw new KeyNotFoundException(
                    "Unul sau mai multe atașamente " +
                    "nu sunt disponibile.");
            }

            if (attachment.ChatMessageId.HasValue)
            {
                throw new InvalidOperationException(
                    "Un atașament este deja asociat " +
                    "unui mesaj.");
            }

            if (attachment.Status !=
                    ChatAttachmentStatus.Ready ||
                attachment.DeletedAt.HasValue ||
                attachment.BlobDeletedAt.HasValue ||
                !attachment.UploadedAt.HasValue ||
                !attachment.ValidatedAt.HasValue ||
                !IsValidAttachmentSha256(
                    attachment.Sha256Hash) ||
                string.IsNullOrWhiteSpace(
                    attachment.BlobName))
            {
                throw new InvalidOperationException(
                    "Unul sau mai multe atașamente " +
                    "nu sunt pregătite pentru trimitere.");
            }

            if (!attachment.ExpiresAt.HasValue ||
                attachment.ExpiresAt.Value <= nowUtc)
            {
                throw new InvalidOperationException(
                    "Unul sau mai multe atașamente " +
                    "au expirat.");
            }

            if (attachment.UploadedAt.Value <
                    attachment.CreatedAt ||
                attachment.ValidatedAt.Value <
                    attachment.UploadedAt.Value ||
                attachment.ValidatedAt.Value > nowUtc)
            {
                throw new InvalidOperationException(
                    "Datele de validare ale " +
                    "atașamentului sunt invalide.");
            }

            var normalizedFileName =
                ChatAttachmentPolicy.NormalizeFileName(
                    attachment.OriginalFileName);

            var metadata =
                ChatAttachmentPolicy.ValidateMetadata(
                    normalizedFileName,
                    attachment.ContentType,
                    attachment.SizeBytes);

            if (metadata.Type != attachment.Type ||
                !string.Equals(
                    metadata.ContentType,
                    attachment.ContentType,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    normalizedFileName,
                    attachment.OriginalFileName,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Metadatele atașamentului sunt invalide.");
            }

            var maxSizeBytes = attachment.Type switch
            {
                ChatAttachmentType.Image =>
                    MaxImageSizeBytes,

                ChatAttachmentType.Document =>
                    MaxDocumentSizeBytes,

                _ => throw new InvalidOperationException(
                    "Tipul atașamentului nu este acceptat.")
            };

            if (attachment.SizeBytes <= 0 ||
                attachment.SizeBytes > maxSizeBytes)
            {
                throw new InvalidOperationException(
                    "Dimensiunea atașamentului " +
                    "nu este permisă.");
            }

            totalSizeBytes = checked(
                totalSizeBytes + attachment.SizeBytes);

            if (totalSizeBytes >
                MaxTotalAttachmentSizeBytes)
            {
                throw new InvalidOperationException(
                    "Dimensiunea totală a atașamentelor " +
                    $"nu poate depăși " +
                    $"{MaxTotalAttachmentSizeBytes / (1024 * 1024)} MiB.");
            }
        }

        return attachments;
    }

    private static bool IsValidAttachmentSha256(
        string? hash)
    {
        if (hash is null || hash.Length != 64)
        {
            return false;
        }

        foreach (var character in hash)
        {
            if (!(character is >= '0' and <= '9') &&
                !(character is >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}