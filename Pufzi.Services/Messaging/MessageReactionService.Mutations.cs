using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageReactionService
{
    public async Task<MessageReactionUpdateResponse>
        SetReactionAsync(
            ChatActorContext actor,
            Guid conversationId,
            Guid messageId,
            SetMessageReactionRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateIdentifiers(
            conversationId,
            messageId);

        var emoji =
            MessageReactionPolicy.NormalizeEmoji(
                request.Emoji);

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var (conversation, participant, message) =
            await LockReactionContextAsync(
                actor,
                initialParticipant,
                messageId,
                cancellationToken);

        var reaction =
            await GetOwnReaction(
                    message.Id,
                    participant)
                .AsTracking()
                .SingleOrDefaultAsync(
                    cancellationToken);

        var wasUpdated = false;

        var nowUtc = DateTime.UtcNow;

        if (reaction is null)
        {
            reaction = new ChatMessageReaction
            {
                Id = Guid.NewGuid(),

                ChatMessageId = message.Id,

                UserId = participant.UserId,

                ParticipantType = participant.Type,

                BusinessMembershipId =
                    participant.BusinessMembershipId,

                Emoji = emoji,

                CreatedAt = nowUtc,

                UpdatedAt = nowUtc
            };

            _dbContext.ChatMessageReactions.Add(
                reaction);

            wasUpdated = true;
        }
        else if (!string.Equals(
                     reaction.Emoji,
                     emoji,
                     StringComparison.Ordinal))
        {
            reaction.Emoji = emoji;

            reaction.UpdatedAt = nowUtc;

            wasUpdated = true;
        }

        if (wasUpdated)
        {
            _chatOutboxWriter.Enqueue(
                new ChatOutboxWriteRequest
                {
                    ConversationId = conversation.Id,

                    ChatMessageId = message.Id,

                    Type =
                        ChatEventType.MessageReactionAdded
                });

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        var response =
            await BuildReactionUpdateResponseAsync(
                conversation.Id,
                message.Id,
                participant,
                wasUpdated,
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    public async Task<MessageReactionUpdateResponse>
    RemoveReactionAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ValidateIdentifiers(
            conversationId,
            messageId);

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var (conversation, participant, message) =
            await LockReactionContextAsync(
                actor,
                initialParticipant,
                messageId,
                cancellationToken);

        var reaction =
            await GetOwnReaction(
                    message.Id,
                    participant)
                .AsTracking()
                .SingleOrDefaultAsync(
                    cancellationToken);

        var wasUpdated = reaction is not null;

        if (reaction is not null)
        {
            _dbContext.ChatMessageReactions.Remove(
                reaction);

            _chatOutboxWriter.Enqueue(
                new ChatOutboxWriteRequest
                {
                    ConversationId = conversation.Id,

                    ChatMessageId = message.Id,

                    Type =
                        ChatEventType.MessageReactionRemoved
                });

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        var response =
            await BuildReactionUpdateResponseAsync(
                conversation.Id,
                message.Id,
                participant,
                wasUpdated,
                cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private async Task<MessageReactionUpdateResponse>
    BuildReactionUpdateResponseAsync(
        Guid conversationId,
        Guid messageId,
        ConversationParticipant participant,
        bool wasUpdated,
        CancellationToken cancellationToken)
    {
        var summary =
            await GetReactionSummaryAsync(
                messageId,
                participant,
                cancellationToken);

        var currentReaction = summary
            .SingleOrDefault(x => x.IsMine)
            ?.Emoji;

        return new MessageReactionUpdateResponse
        {
            ConversationId = conversationId,

            MessageId = messageId,

            WasUpdated = wasUpdated,

            CurrentReaction = currentReaction,

            Reactions = summary
        };
    }
}