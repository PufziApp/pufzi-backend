using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Antivirus;
using Pufzi.Services.Messaging.Security;
using Pufzi.Services.Messaging.Validation;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatAttachmentService
{
    private const int UploadBufferSize = 64 * 1024;

    private static long MaxUploadSizeBytes =>
        Math.Max(
            ChatAttachmentPolicy.MaxImageSizeBytes,
            ChatAttachmentPolicy.MaxDocumentSizeBytes);

    private const int MaxConcurrentUploads = 4;

    private const int MaxConcurrentUploadsPerUser = 2;

    private static readonly object UploadGateSync = new();

    private static readonly Dictionary<Guid, int>
        ActiveUploadsByUser = new();

    private static int _activeUploads;

    public async Task<ChatAttachmentStatusResponse>
        UploadAttachmentAsync(
            ChatActorContext actor,
            Guid conversationId,
            Guid attachmentId,
            Stream content,
            long contentLength,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(content);

        ValidateConversationId(conversationId);
        ValidateAttachmentId(attachmentId);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "Fișierul nu poate fi citit.");
        }

        if (contentLength <= 0 ||
            contentLength > MaxUploadSizeBytes)
        {
            throw new ArgumentException(
                "Dimensiunea fișierului este invalidă.");
        }

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var attachment =
            await LoadUploadAttachmentAsync(
                conversationId,
                attachmentId,
                cancellationToken);

        RequireAttachmentOwnership(
            attachment,
            participant);

        EnsureAttachmentNotExpired(
            attachment,
            DateTime.UtcNow);

        if (attachment.ChatMessageId.HasValue)
        {
            throw new InvalidOperationException(
                "Atașamentul este deja asociat unui mesaj.");
        }

        if (attachment.Status ==
            ChatAttachmentStatus.Ready)
        {
            EnsureAttachmentDownloadable(
                attachment,
                DateTime.UtcNow);

            if (attachment.SizeBytes != contentLength)
            {
                throw new ArgumentException(
                    "Dimensiunea fișierului nu coincide " +
                    "cu dimensiunea declarată.");
            }

            return MapUploadStatus(
                attachment,
                participant);
        }

        EnsurePendingUpload(
            attachment,
            contentLength);

        cancellationToken.ThrowIfCancellationRequested();

        var uploadUserId = participant.UserId;

        if (!TryAcquireUploadSlot(uploadUserId))
        {
            throw new ChatRateLimitExceededException(
                TimeSpan.FromSeconds(5));
        }

        var reserved = false;

        var blobUploadAttempted = false;

        try
        {
            using var timeoutSource =
                CancellationTokenSource
                    .CreateLinkedTokenSource(
                        cancellationToken);

            timeoutSource.CancelAfter(
                TimeSpan.FromMinutes(5));

            var uploadToken = timeoutSource.Token;

            var temporaryPath = Path.Combine(
                Path.GetTempPath(),
                $"pufzi-chat-{Guid.NewGuid():N}.tmp");

            var fileOptions = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.ReadWrite,
                Share = FileShare.None,
                BufferSize = UploadBufferSize,

                Options =
                    FileOptions.Asynchronous |
                    FileOptions.DeleteOnClose
            };

            if (!OperatingSystem.IsWindows())
            {
                fileOptions.UnixCreateMode =
                    UnixFileMode.UserRead |
                    UnixFileMode.UserWrite;
            }

            await using var temporaryFile =
                new FileStream(
                    temporaryPath,
                    fileOptions);

            await CopyUploadContentAsync(
                content,
                temporaryFile,
                attachment.SizeBytes,
                uploadToken);

            attachment =
                await ReserveAttachmentUploadAsync(
                    actor,
                    participant,
                    conversationId,
                    attachmentId,
                    contentLength,
                    uploadToken);

            reserved = true;

            var rejectionCode =
                await ValidateUploadedContentAsync(
                    temporaryFile,
                    attachment.OriginalFileName,
                    uploadToken);

            if (rejectionCode is not null)
            {
                return await RejectUploadAsync(
                    actor,
                    participant,
                    attachment,
                    rejectionCode,
                    uploadToken);
            }

            temporaryFile.Position = 0;

            var hash = await SHA256.HashDataAsync(
                temporaryFile,
                uploadToken);

            var sha256Hash =
                Convert.ToHexString(hash)
                    .ToLowerInvariant();

            temporaryFile.Position = 0;

            var antivirusResult =
                await _antivirusScanner.ScanAsync(
                    temporaryFile,
                    uploadToken);

            if (antivirusResult.Status !=
                AntivirusScanStatus.Clean)
            {
                var antivirusRejectionCode =
                    antivirusResult.Status ==
                        AntivirusScanStatus.Infected
                        ? "UnsafeFile"
                        : "AntivirusUnavailable";

                return await RejectUploadAsync(
                    actor,
                    participant,
                    attachment,
                    antivirusRejectionCode,
                    uploadToken);
            }

            await RevalidatePendingUploadAsync(
                actor,
                participant,
                attachment,
                uploadToken);

            temporaryFile.Position = 0;

            blobUploadAttempted = true;

            await _privateBlobStorage.UploadAsync(
                temporaryFile,
                attachment.BlobName,
                attachment.ContentType,
                uploadToken);

            return await CompleteUploadAsync(
                actor,
                participant,
                attachment,
                sha256Hash,
                uploadToken);
        }
        catch
        {
            if (reserved)
            {
                await TryRejectFailedUploadAsync(
                    conversationId,
                    attachmentId);

                if (blobUploadAttempted)
                {
                    await TryDeleteFailedUploadBlobAsync(
                        conversationId,
                        attachmentId,
                        attachment.BlobName);
                }
            }

            throw;
        }
        finally
        {
            ReleaseUploadSlot(uploadUserId);
        }
    }

    private static bool TryAcquireUploadSlot(Guid userId)
    {
        lock (UploadGateSync)
        {
            ActiveUploadsByUser.TryGetValue(
                userId,
                out var userUploads);

            if (_activeUploads >= MaxConcurrentUploads ||
                userUploads >= MaxConcurrentUploadsPerUser)
            {
                return false;
            }

            ActiveUploadsByUser[userId] = userUploads + 1;

            _activeUploads++;

            return true;
        }
    }

    private static void ReleaseUploadSlot(Guid userId)
    {
        lock (UploadGateSync)
        {
            var userUploads =
                ActiveUploadsByUser[userId];

            if (userUploads <= 1)
            {
                ActiveUploadsByUser.Remove(userId);
            }
            else
            {
                ActiveUploadsByUser[userId] =
                    userUploads - 1;
            }

            _activeUploads--;
        }
    }

    private async Task<ChatMessageAttachment>
        LoadUploadAttachmentAsync(
            Guid conversationId,
            Guid attachmentId,
            CancellationToken cancellationToken)
    {
        return await _dbContext.ChatMessageAttachments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.Id == attachmentId &&
                    x.ConversationId == conversationId,
                cancellationToken)
            ?? throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
    }

    private static void EnsurePendingUpload(
        ChatMessageAttachment attachment,
        long contentLength)
    {
        if (attachment.Status !=
                ChatAttachmentStatus.PendingUpload ||
            attachment.ChatMessageId.HasValue ||
            attachment.DeletedAt.HasValue ||
            attachment.BlobDeletedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Atașamentul nu permite încărcarea.");
        }

        if (attachment.SizeBytes != contentLength)
        {
            throw new ArgumentException(
                "Dimensiunea fișierului nu coincide " +
                "cu dimensiunea declarată.");
        }
    }

    private static async Task CopyUploadContentAsync(
        Stream source,
        Stream destination,
        long expectedSize,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[UploadBufferSize];

        long totalBytes = 0;

        while (true)
        {
            var bytesRead = await source.ReadAsync(
                buffer.AsMemory(),
                cancellationToken);

            if (bytesRead == 0)
            {
                break;
            }

            totalBytes += bytesRead;

            if (totalBytes > expectedSize ||
                totalBytes > MaxUploadSizeBytes)
            {
                throw new ArgumentException(
                    "Fișierul depășește dimensiunea permisă.");
            }

            await destination.WriteAsync(
                buffer.AsMemory(0, bytesRead),
                cancellationToken);
        }

        if (totalBytes != expectedSize)
        {
            throw new ArgumentException(
                "Fișierul este incomplet sau are " +
                "o dimensiune diferită de cea declarată.");
        }

        await destination.FlushAsync(
            cancellationToken);

        destination.Position = 0;
    }

    private async Task<ChatMessageAttachment>
        ReserveAttachmentUploadAsync(
            ChatActorContext actor,
            ConversationParticipant initialParticipant,
            Guid conversationId,
            Guid attachmentId,
            long contentLength,
            CancellationToken cancellationToken)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        await _chatMembershipService.LockBusinessAsync(
            initialParticipant.Conversation.BusinessId,
            cancellationToken);

        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                conversationId,
                cancellationToken);

        var attachment =
            await LoadUploadAttachmentAsync(
                conversationId,
                attachmentId,
                cancellationToken);

        RequireAttachmentOwnership(
            attachment,
            participant);

        var nowUtc = DateTime.UtcNow;

        EnsureAttachmentNotExpired(
            attachment,
            nowUtc);

        EnsurePendingUpload(
            attachment,
            contentLength);

        if (!await HasOtherActiveParticipantsAsync(
                participant,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Conversația nu are alți participanți activi.");
        }

        var affectedRows =
            await _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Id == attachmentId &&
                    x.ConversationId == conversationId &&
                    x.Status ==
                        ChatAttachmentStatus.PendingUpload &&
                    x.ChatMessageId == null &&
                    x.DeletedAt == null &&
                    x.ExpiresAt > nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.PendingValidation)
                        .SetProperty(
                            x => x.UploadedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    cancellationToken);

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "Atașamentul este deja procesat " +
                "sau nu mai este disponibil.");
        }

        await transaction.CommitAsync(
            cancellationToken);

        attachment.Status =
            ChatAttachmentStatus.PendingValidation;

        attachment.UploadedAt = nowUtc;

        attachment.UpdatedAt = nowUtc;

        return attachment;
    }

    private async Task<ConversationParticipant>
        RequireSameUploadParticipantAsync(
            ChatActorContext actor,
            ConversationParticipant initialParticipant,
            Guid conversationId,
            CancellationToken cancellationToken)
    {
        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        if (participant.Id != initialParticipant.Id ||
            participant.JoinedAt !=
                initialParticipant.JoinedAt ||
            participant.Conversation.BusinessId !=
                initialParticipant.Conversation.BusinessId)
        {
            throw new UnauthorizedAccessException(
                "Participarea la conversație s-a modificat.");
        }

        return participant;
    }

    private static async Task<string?>
        ValidateUploadedContentAsync(
            Stream content,
            string fileName,
            CancellationToken cancellationToken)
    {
        var validSignature =
            await ChatAttachmentSignatureValidator
                .HasValidSignatureAsync(
                    content,
                    fileName,
                    cancellationToken);

        if (!validSignature)
        {
            return "InvalidFileSignature";
        }

        var extension = Path.GetExtension(fileName)
            .ToLowerInvariant();

        if (extension is ".docx" or ".xlsx")
        {
            var validOfficeDocument =
                await ChatOfficeDocumentValidator
                    .IsValidAsync(
                        content,
                        fileName,
                        cancellationToken);

            if (!validOfficeDocument)
            {
                return "InvalidOfficeDocument";
            }
        }

        return null;
    }

    private async Task RevalidatePendingUploadAsync(
        ChatActorContext actor,
        ConversationParticipant initialParticipant,
        ChatMessageAttachment initialAttachment,
        CancellationToken cancellationToken)
    {
        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                initialAttachment.ConversationId,
                cancellationToken);

        var attachment =
            await LoadUploadAttachmentAsync(
                initialAttachment.ConversationId,
                initialAttachment.Id,
                cancellationToken);

        RequireAttachmentOwnership(
            attachment,
            participant);

        EnsureAttachmentNotExpired(
            attachment,
            DateTime.UtcNow);

        EnsurePendingValidation(attachment);
    }

    private static void EnsurePendingValidation(
        ChatMessageAttachment attachment)
    {
        if (attachment.Status !=
                ChatAttachmentStatus.PendingValidation ||
            attachment.ChatMessageId.HasValue ||
            attachment.DeletedAt.HasValue ||
            attachment.BlobDeletedAt.HasValue ||
            !attachment.UploadedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Atașamentul nu mai poate fi validat.");
        }
    }

    private async Task<ChatAttachmentStatusResponse>
        CompleteUploadAsync(
            ChatActorContext actor,
            ConversationParticipant initialParticipant,
            ChatMessageAttachment initialAttachment,
            string sha256Hash,
            CancellationToken cancellationToken)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        await _chatMembershipService.LockBusinessAsync(
            initialParticipant.Conversation.BusinessId,
            cancellationToken);

        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                initialAttachment.ConversationId,
                cancellationToken);

        var attachment =
            await LoadUploadAttachmentAsync(
                initialAttachment.ConversationId,
                initialAttachment.Id,
                cancellationToken);

        RequireAttachmentOwnership(
            attachment,
            participant);

        EnsurePendingValidation(attachment);

        var nowUtc = DateTime.UtcNow;

        EnsureAttachmentNotExpired(
            attachment,
            nowUtc);

        if (!await HasOtherActiveParticipantsAsync(
                participant,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Conversația nu mai permite trimiterea.");
        }

        var affectedRows =
            await _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Id == attachment.Id &&
                    x.ConversationId ==
                        attachment.ConversationId &&
                    x.Status ==
                        ChatAttachmentStatus.PendingValidation &&
                    x.ChatMessageId == null &&
                    x.DeletedAt == null &&
                    x.ExpiresAt > nowUtc)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.Ready)
                        .SetProperty(
                            x => x.Sha256Hash,
                            sha256Hash)
                        .SetProperty(
                            x => x.ValidatedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc)
                        .SetProperty(
                            x => x.RejectionReason,
                            (string?)null),
                    cancellationToken);

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "Atașamentul nu mai poate fi finalizat.");
        }

        await transaction.CommitAsync(
            cancellationToken);

        attachment.Status =
            ChatAttachmentStatus.Ready;

        attachment.Sha256Hash = sha256Hash;

        attachment.ValidatedAt = nowUtc;

        attachment.UpdatedAt = nowUtc;

        attachment.RejectionReason = null;

        return MapUploadStatus(
            attachment,
            participant);
    }

    private async Task<ChatAttachmentStatusResponse>
        RejectUploadAsync(
            ChatActorContext actor,
            ConversationParticipant initialParticipant,
            ChatMessageAttachment attachment,
            string rejectionCode,
            CancellationToken cancellationToken)
    {
        var participant =
            await RequireSameUploadParticipantAsync(
                actor,
                initialParticipant,
                attachment.ConversationId,
                cancellationToken);

        var nowUtc = DateTime.UtcNow;

        var affectedRows =
            await _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Id == attachment.Id &&
                    x.ConversationId ==
                        attachment.ConversationId &&
                    x.Status ==
                        ChatAttachmentStatus.PendingValidation &&
                    x.ChatMessageId == null &&
                    x.DeletedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.Rejected)
                        .SetProperty(
                            x => x.RejectionReason,
                            rejectionCode)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    cancellationToken);

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "Starea atașamentului s-a modificat.");
        }

        attachment.Status =
            ChatAttachmentStatus.Rejected;

        attachment.RejectionReason = rejectionCode;

        attachment.UpdatedAt = nowUtc;

        return MapUploadStatus(
            attachment,
            participant);
    }

    private async Task TryRejectFailedUploadAsync(
        Guid conversationId,
        Guid attachmentId)
    {
        try
        {
            using var cleanupSource =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(15));

            var nowUtc = DateTime.UtcNow;

            await _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Id == attachmentId &&
                    x.ConversationId == conversationId &&
                    x.Status ==
                        ChatAttachmentStatus.PendingValidation &&
                    x.ChatMessageId == null &&
                    x.DeletedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.Rejected)
                        .SetProperty(
                            x => x.RejectionReason,
                            "UploadProcessingFailed")
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    cleanupSource.Token);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Chat attachment cleanup failed: {0}",
                exception.GetType().Name);
        }
    }

    private async Task TryDeleteFailedUploadBlobAsync(
        Guid conversationId,
        Guid attachmentId,
        string blobName)
    {
        try
        {
            using var cleanupSource =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(15));

            var cleanupToken =
                cleanupSource.Token;

            var canDelete =
                await _dbContext.ChatMessageAttachments
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.Id == attachmentId &&
                            x.ConversationId == conversationId &&
                            x.BlobName == blobName &&
                            x.ChatMessageId == null &&

                            (
                                x.Status ==
                                    ChatAttachmentStatus.Rejected ||

                                x.Status ==
                                    ChatAttachmentStatus.Deleted
                            ),
                        cleanupToken);

            if (!canDelete)
            {
                return;
            }

            await _privateBlobStorage.DeleteIfExistsAsync(
                blobName,
                cleanupToken);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Failed upload blob cleanup failed: {0}, {1}",
                attachmentId,
                exception.GetType().Name);
        }
    }

    private static ChatAttachmentStatusResponse
        MapUploadStatus(
            ChatMessageAttachment attachment,
            ConversationParticipant participant)
    {
        var isOwner =
            IsAttachmentOwner(
                attachment,
                participant) &&
            attachment.CreatedAt >= participant.JoinedAt;

        var isUnattached =
            !attachment.ChatMessageId.HasValue;

        var isNotDeleted =
            attachment.Status !=
                ChatAttachmentStatus.Deleted &&
            !attachment.DeletedAt.HasValue;

        var isNotExpired =
            attachment.ExpiresAt.HasValue &&
            attachment.ExpiresAt.Value > DateTime.UtcNow;

        return new ChatAttachmentStatusResponse
        {
            Id = attachment.Id,

            ConversationId =
                attachment.ConversationId,

            MessageId =
                attachment.ChatMessageId,

            Type = attachment.Type.ToString(),

            Status = attachment.Status.ToString(),

            OriginalFileName =
                attachment.OriginalFileName,

            ContentType =
                attachment.ContentType,

            SizeBytes =
                attachment.SizeBytes,

            RejectionCode =
                attachment.Status ==
                    ChatAttachmentStatus.Rejected
                    ? attachment.RejectionReason
                    : null,

            CanAttach =
                isOwner &&
                isUnattached &&
                isNotDeleted &&
                isNotExpired &&
                !attachment.BlobDeletedAt.HasValue &&
                attachment.Status ==
                    ChatAttachmentStatus.Ready,

            CanDelete =
                isOwner &&
                isUnattached &&
                isNotDeleted &&
                attachment.Status !=
                    ChatAttachmentStatus.PendingValidation,

            CreatedAt = attachment.CreatedAt,

            UpdatedAt = attachment.UpdatedAt,

            UploadedAt = attachment.UploadedAt,

            ValidatedAt = attachment.ValidatedAt,

            ExpiresAt = attachment.ExpiresAt
        };
    }
}