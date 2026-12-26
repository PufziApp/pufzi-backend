using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    public async Task<int> CleanupDeletedAttachmentMetadataAsync(
        CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var cutoff =
            nowUtc.AddDays(
                -_options.DeletedUnattachedAttachmentRetentionDays);

        var query =
            _dbContext.ChatMessageAttachments
                .Where(x =>
                    x.Status ==
                        ChatAttachmentStatus.Deleted &&

                    x.ChatMessageId == null &&

                    x.DeletedAt != null &&
                    x.DeletedAt <= cutoff &&

                    x.BlobDeletedAt != null &&
                    x.BlobDeletedAt <= cutoff);

        var batchIds =
            query
                .OrderBy(x => x.BlobDeletedAt)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .Take(_options.BatchSize);

        return await ExecuteBatchesAsync(
            token => query
                .Where(x => batchIds.Contains(x.Id))
                .ExecuteDeleteAsync(token),
            cancellationToken);
    }
}