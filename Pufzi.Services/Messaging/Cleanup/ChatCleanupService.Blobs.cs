using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    private static readonly TimeSpan BlobDeletionTimeout =
        TimeSpan.FromSeconds(15);

    public async Task<(
        int BlobsMarkedDeleted,
        int Failed)> CleanupDeletedAttachmentBlobsAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var deletionCutoff =
            nowUtc.AddMinutes(
                -_options.BlobDeletionGraceMinutes);

        var retryCutoff =
            nowUtc.AddSeconds(
                -_options.ErrorRetryDelaySeconds);

        var totalDeleted = 0;
        var totalFailed = 0;

        for (var batch = 0;
             batch < _options.MaxBatchesPerRun;
             batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var attachments =
                await _dbContext.ChatMessageAttachments
                    .AsNoTracking()
                    .Where(x =>
                        x.Status ==
                            ChatAttachmentStatus.Deleted &&

                        x.DeletedAt != null &&
                        x.DeletedAt <= deletionCutoff &&

                        x.BlobDeletedAt == null &&
                        x.UpdatedAt <= retryCutoff &&

                        (
                            x.ChatMessageId == null ||
                            (
                                x.ChatMessage != null &&
                                x.ChatMessage.DeletedAt != null
                            )
                        ))
                    .OrderBy(x => x.UpdatedAt)
                    .ThenBy(x => x.Id)
                    .Select(x => new
                    {
                        x.Id,
                        x.ConversationId,
                        x.BlobName,
                        x.DeletedAt,

                        BusinessId =
                            x.Conversation.BusinessId
                    })
                    .Take(_options.BatchSize)
                    .ToListAsync(cancellationToken);

            if (attachments.Count == 0)
            {
                break;
            }

            foreach (var attachment in attachments)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                var attachmentQuery =
                    _dbContext.ChatMessageAttachments
                        .Where(x =>
                            x.Id == attachment.Id &&
                            x.BlobName == attachment.BlobName &&
                            x.DeletedAt == attachment.DeletedAt &&
                            x.Status ==
                                ChatAttachmentStatus.Deleted &&
                            x.BlobDeletedAt == null);

                try
                {
                    var expectedBlobName =
                        $"messaging/{attachment.BusinessId:N}/" +
                        $"{attachment.ConversationId:N}/" +
                        $"{attachment.Id:N}";

                    if (!string.Equals(
                            attachment.BlobName,
                            expectedBlobName,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            "Unexpected chat attachment blob name.");
                    }

                    using var timeoutSource =
                        CancellationTokenSource
                            .CreateLinkedTokenSource(
                                cancellationToken);

                    timeoutSource.CancelAfter(
                        BlobDeletionTimeout);

                    await _privateBlobStorage
                        .DeleteIfExistsAsync(
                            attachment.BlobName,
                            timeoutSource.Token);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    totalFailed++;

                    var failedAt =
                        _timeProvider.GetUtcNow().UtcDateTime;

                    await attachmentQuery
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    x => x.UpdatedAt,
                                    failedAt),
                            cancellationToken);

                    _logger.LogWarning(
                        "Chat attachment blob cleanup failed. " +
                        "AttachmentId: {AttachmentId}, " +
                        "ExceptionType: {ExceptionType}.",
                        attachment.Id,
                        exception.GetType().Name);

                    continue;
                }

                var completedAt =
                    _timeProvider.GetUtcNow().UtcDateTime;

                var affectedRows =
                    await attachmentQuery
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    x => x.BlobDeletedAt,
                                    (DateTime?)completedAt)
                                .SetProperty(
                                    x => x.UpdatedAt,
                                    completedAt),
                            cancellationToken);

                totalDeleted += affectedRows;
            }

            if (attachments.Count < _options.BatchSize)
            {
                break;
            }
        }

        return (
            totalDeleted,
            totalFailed);
    }
}