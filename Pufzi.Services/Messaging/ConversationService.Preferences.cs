using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public sealed partial class ConversationService
{
    public Task<ConversationResponse> SetMutedAsync(
        ChatActorContext actor,
        Guid conversationId,
        bool isMuted,
        CancellationToken cancellationToken = default)
    {
        return UpdateParticipantPreferencesAsync(
            actor,
            conversationId,
            isMuted,
            null,
            cancellationToken);
    }

    public Task<ConversationResponse> SetArchivedAsync(
        ChatActorContext actor,
        Guid conversationId,
        bool isArchived,
        CancellationToken cancellationToken = default)
    {
        return UpdateParticipantPreferencesAsync(
            actor,
            conversationId,
            null,
            isArchived,
            cancellationToken);
    }

    private async Task<ConversationResponse> UpdateParticipantPreferencesAsync(
        ChatActorContext actor,
        Guid conversationId,
        bool? isMuted,
        bool? isArchived,
        CancellationToken cancellationToken)
    {
        await using (
            var transaction =
                await _dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken))
        {
            var participant =
                await _chatAccessService
                    .RequireConversationAccessAsync(
                        actor,
                        conversationId,
                        cancellationToken);

            var participants =
                await _dbContext.ConversationParticipants
                    .FromSqlInterpolated(
                        $"""
                        SELECT *
                        FROM "ConversationParticipants"
                        WHERE "Id" = {participant.Id}
                        FOR UPDATE
                        """)
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);

            var currentParticipant =
                participants.SingleOrDefault();

            if (currentParticipant is null ||
                !currentParticipant.IsActive ||
                currentParticipant.LeftAt.HasValue)
            {
                throw new KeyNotFoundException(
                    "Conversația nu a fost găsită.");
            }

            var authorizedParticipant =
                await _chatAccessService
                    .RequireConversationAccessAsync(
                        actor,
                        conversationId,
                        cancellationToken);

            if (authorizedParticipant.Id !=
                currentParticipant.Id)
            {
                throw new KeyNotFoundException(
                    "Conversația nu a fost găsită.");
            }

            var participantQuery =
                _dbContext.ConversationParticipants
                    .Where(x =>
                        x.Id == currentParticipant.Id &&
                        x.ConversationId == conversationId &&
                        x.IsActive &&
                        x.LeftAt == null);

            var nowUtc = DateTime.UtcNow;

            if (isMuted.HasValue &&
                currentParticipant.IsMuted != isMuted.Value)
            {
                var mutedValue = isMuted.Value;

                var affectedRows =
                    await participantQuery.ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.IsMuted,
                                mutedValue)
                            .SetProperty(
                                x => x.UpdatedAt,
                                nowUtc),
                        cancellationToken);

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Preferințele conversației nu au putut fi actualizate.");
                }
            }

            if (isArchived.HasValue &&
                currentParticipant.IsArchived != isArchived.Value)
            {
                var archivedValue = isArchived.Value;

                var affectedRows =
                    await participantQuery.ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                x => x.IsArchived,
                                archivedValue)
                            .SetProperty(
                                x => x.UpdatedAt,
                                nowUtc),
                        cancellationToken);

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Preferințele conversației nu au putut fi actualizate.");
                }
            }

            await transaction.CommitAsync(
                cancellationToken);
        }

        return await BuildConversationResponseAsync(
            actor,
            conversationId,
            cancellationToken);
    }
}