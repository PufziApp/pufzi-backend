using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    public async Task<ChatAttachmentDownloadResult>
        DownloadAttachmentAsync(
            ChatActorContext actor,
            Guid conversationId,
            Guid attachmentId,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);
        ValidateAttachmentId(attachmentId);

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var attachment =
            await _chatAccessService
                .RequireAttachmentAccessAsync(
                    actor,
                    conversationId,
                    attachmentId,
                    cancellationToken);

        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                conversationId,
                cancellationToken);

        EnsureAttachmentVisibility(
            attachment,
            participant);

        EnsureAttachmentDownloadable(
            attachment,
            DateTime.UtcNow);

        var metadata =
            ChatAttachmentPolicy.ValidateMetadata(
                attachment.OriginalFileName,
                attachment.ContentType,
                attachment.SizeBytes);

        if (metadata.Type != attachment.Type)
        {
            throw new InvalidOperationException(
                "Metadatele atașamentului sunt invalide.");
        }

        var fileName =
            ChatAttachmentPolicy.NormalizeFileName(
                attachment.OriginalFileName);

        var download =
            await _privateBlobStorage.DownloadAsync(
                attachment.BlobName,
                cancellationToken);

        try
        {
            if (!download.Content.CanRead ||
                download.ContentLength !=
                    attachment.SizeBytes ||
                !string.Equals(
                    download.ContentType,
                    metadata.ContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Fișierul din storage nu corespunde " +
                    "metadatelor atașamentului.");
            }

            var currentAttachment =
                await _chatAccessService
                    .RequireAttachmentAccessAsync(
                        actor,
                        conversationId,
                        attachmentId,
                        cancellationToken);

            var currentParticipant =
                await RequireSameUploadParticipantAsync(
                    actor,
                    initialParticipant,
                    conversationId,
                    cancellationToken);

            EnsureAttachmentVisibility(
                currentAttachment,
                currentParticipant);

            EnsureAttachmentDownloadable(
                currentAttachment,
                DateTime.UtcNow);

            if (!string.Equals(
                    currentAttachment.BlobName,
                    attachment.BlobName,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    currentAttachment.Sha256Hash,
                    attachment.Sha256Hash,
                    StringComparison.Ordinal) ||
                currentAttachment.SizeBytes !=
                    attachment.SizeBytes ||
                !string.Equals(
                    currentAttachment.ContentType,
                    attachment.ContentType,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    currentAttachment.OriginalFileName,
                    attachment.OriginalFileName,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Atașamentul s-a modificat în timpul " +
                    "operațiunii de descărcare.");
            }

            cancellationToken
                .ThrowIfCancellationRequested();

            return new ChatAttachmentDownloadResult
            {
                Content = download.Content,

                FileName = fileName,

                ContentType = metadata.ContentType,

                ContentLength = download.ContentLength
            };
        }
        catch
        {
            await download.Content.DisposeAsync();

            throw;
        }
    }

    private static void EnsureAttachmentDownloadable(
        ChatMessageAttachment attachment,
        DateTime nowUtc)
    {
        if (attachment.Status !=
                ChatAttachmentStatus.Ready ||
            attachment.DeletedAt.HasValue ||
            attachment.BlobDeletedAt.HasValue ||
            !attachment.UploadedAt.HasValue ||
            !attachment.ValidatedAt.HasValue ||
            !IsValidStoredSha256(
                attachment.Sha256Hash) ||
            string.IsNullOrWhiteSpace(
                attachment.BlobName) ||
            attachment.SizeBytes <= 0)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu este disponibil.");
        }

        if (!attachment.ChatMessageId.HasValue)
        {
            EnsureAttachmentNotExpired(
                attachment,
                nowUtc);
        }
    }

    private static bool IsValidStoredSha256(
        string? hash)
    {
        return hash is { Length: 64 } &&
               hash.All(character =>
                   character is >= '0' and <= '9' ||
                   character is >= 'a' and <= 'f');
    }
}