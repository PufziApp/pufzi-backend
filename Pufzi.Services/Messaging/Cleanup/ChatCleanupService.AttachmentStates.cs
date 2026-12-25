using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    public async Task<(
        int Recovered,
        int ExpiredMarkedDeleted)> CleanupAttachmentStatesAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var recovered =
            await RecoverAbandonedAttachmentsAsync(
                nowUtc,
                cancellationToken);

        var expired =
            await ExpireUnattachedAttachmentsAsync(
                nowUtc,
                cancellationToken);

        return (
            recovered,
            expired);
    }

    private async Task<int> RecoverAbandonedAttachmentsAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var cutoff =
            nowUtc.AddMinutes(
                -_options.PendingValidationTimeoutMinutes);

        var query =
            _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Status ==
                        ChatAttachmentStatus.PendingValidation &&

                    x.ChatMessageId == null &&
                    x.DeletedAt == null &&
                    x.BlobDeletedAt == null &&

                    x.UploadedAt != null &&
                    x.UploadedAt <= cutoff &&
                    x.UpdatedAt <= cutoff);

        var batchIds =
            query
                .OrderBy(x => x.UploadedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        return await ExecuteBatchesAsync(
            token => query
                .Where(x => batchIds.Contains(x.Id))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.Rejected)
                        .SetProperty(
                            x => x.RejectionReason,
                            "UploadValidationTimedOut")
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    token),
            cancellationToken);
    }

    private async Task<int> ExpireUnattachedAttachmentsAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var query =
            _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.ChatMessageId == null &&
                    x.DeletedAt == null &&
                    x.BlobDeletedAt == null &&

                    x.ExpiresAt != null &&
                    x.ExpiresAt <= nowUtc &&

                    (
                        x.Status ==
                            ChatAttachmentStatus.PendingUpload ||

                        x.Status ==
                            ChatAttachmentStatus.Ready ||

                        x.Status ==
                            ChatAttachmentStatus.Rejected
                    ));

        var batchIds =
            query
                .OrderBy(x => x.ExpiresAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        return await ExecuteBatchesAsync(
            token => query
                .Where(x => batchIds.Contains(x.Id))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            x => x.Status,
                            ChatAttachmentStatus.Deleted)
                        .SetProperty(
                            x => x.DeletedAt,
                            (DateTime?)nowUtc)
                        .SetProperty(
                            x => x.UpdatedAt,
                            nowUtc),
                    token),
            cancellationToken);
    }
}