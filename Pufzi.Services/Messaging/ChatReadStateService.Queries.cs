using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatReadStateService
{
    public async Task<ConversationReadStateResponse>
        GetReadStateAsync(
            ChatActorContext actor,
            Guid conversationId,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateConversationId(conversationId);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var conversation =
            await _dbContext.Conversations
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == conversationId,
                    cancellationToken)
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");

        var response =
            await BuildReadStateAsync(
                conversation,
                participant,
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }
}