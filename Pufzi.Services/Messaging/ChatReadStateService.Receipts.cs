using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Mapping;
using System.Data;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatReadStateService
{
    public async Task<ConversationReadReceiptsResponse>
        GetReadReceiptsAsync(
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

        var currentParticipant =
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

        var participants =
            await GetActiveParticipants()
                .Where(x =>
                    x.ConversationId == conversationId)
                .Include(x => x.User)
                .OrderBy(x => x.JoinedAt)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

        long? customerLastReadSequence = null;

        long? businessLastReadSequence = null;

        if (conversation.Type ==
            ConversationType.CustomerBusiness)
        {
            customerLastReadSequence =
                participants
                    .Where(x =>
                        x.Type ==
                            ChatParticipantType.Customer)
                    .Select(x =>
                        GetEffectiveReadSequence(
                            x,
                            currentParticipant,
                            conversation))
                    .Max();

            businessLastReadSequence =
                participants
                    .Where(x =>
                        x.Type ==
                            ChatParticipantType.BusinessMember)
                    .Select(x =>
                        GetEffectiveReadSequence(
                            x,
                            currentParticipant,
                            conversation))
                    .Max();
        }

        IEnumerable<ConversationParticipant>
            visibleParticipants = participants;

        if (currentParticipant.Type ==
            ChatParticipantType.Customer)
        {
            visibleParticipants =
                visibleParticipants.Where(x =>
                    x.Id == currentParticipant.Id);
        }

        var items = visibleParticipants
            .Select(MapParticipantReadState)
            .ToArray();

        var response =
            new ConversationReadReceiptsResponse
            {
                ConversationId = conversation.Id,

                Participants = items,

                CustomerLastReadSequence =
                    customerLastReadSequence,

                BusinessLastReadSequence =
                    businessLastReadSequence
            };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private static long? GetEffectiveReadSequence(
        ConversationParticipant participant,
        ConversationParticipant currentParticipant,
        Conversation conversation)
    {
        if (!participant.LastReadAt.HasValue)
        {
            return null;
        }

        if (participant.LastReadAt.Value <
            participant.JoinedAt)
        {
            return null;
        }

        var minimumVisibleSequence = Math.Max(
            participant.VisibleFromSequence,
            currentParticipant.VisibleFromSequence);

        if (participant.LastReadSequence <
            minimumVisibleSequence)
        {
            return null;
        }

        if (participant.LastReadSequence >
            conversation.LastMessageSequence)
        {
            return null;
        }

        return participant.LastReadSequence;
    }

    private ParticipantReadStateResponse MapParticipantReadState(
        ConversationParticipant participant)
    {
        return new ParticipantReadStateResponse
        {
            ParticipantId = participant.Id,

            UserId = participant.UserId,

            Type = participant.Type.ToString(),

            DisplayName =
                ChatParticipantIdentity.GetDisplayName(
                    participant.User),

            BusinessMembershipId =
                participant.BusinessMembershipId,

            AvatarUrl = ResolveAvatarUrl(
                participant.User.ProfileImageBlobName),

            VisibleFromSequence =
                participant.VisibleFromSequence,

            LastReadSequence =
                participant.LastReadSequence,

            LastReadAt = participant.LastReadAt
        };
    }
}