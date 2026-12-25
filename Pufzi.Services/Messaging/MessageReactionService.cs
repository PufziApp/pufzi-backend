using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Infrastructure.Storage;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageReactionService : IMessageReactionService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatAccessService _chatAccessService;
    private readonly IChatMembershipService _chatMembershipService;
    private readonly IChatOutboxWriter _chatOutboxWriter;
    private readonly IBlobStorageService _blobStorage;

    public MessageReactionService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IChatMembershipService chatMembershipService,
        IChatOutboxWriter chatOutboxWriter,
        IBlobStorageService blobStorage)
    {
        _dbContext = dbContext;
        _chatAccessService = chatAccessService;
        _chatMembershipService = chatMembershipService;
        _chatOutboxWriter = chatOutboxWriter;
        _blobStorage = blobStorage;
    }

    private string? ResolveAvatarUrl(string? blobName)
    {
        return string.IsNullOrWhiteSpace(blobName)
            ? null
            : _blobStorage.GetPublicUrl(blobName);
    }

    private IQueryable<ChatMessageReaction> GetMessageReactions(
        Guid messageId)
    {
        return _dbContext.ChatMessageReactions
            .AsNoTracking()
            .Where(x => x.ChatMessageId == messageId);
    }

    private IQueryable<ChatMessageReaction> GetOwnReaction(
        Guid messageId,
        ConversationParticipant participant)
    {
        return _dbContext.ChatMessageReactions
            .Where(x =>
                x.ChatMessageId == messageId &&
                x.UserId == participant.UserId &&
                x.ParticipantType == participant.Type &&
                x.BusinessMembershipId ==
                    participant.BusinessMembershipId);
    }

    private static bool IsOwnReaction(
        ChatMessageReaction reaction,
        ConversationParticipant participant)
    {
        return reaction.UserId == participant.UserId &&
               reaction.ParticipantType == participant.Type &&
               reaction.BusinessMembershipId ==
                   participant.BusinessMembershipId;
    }

    private async Task<IReadOnlyList<MessageReactionSummaryResponse>> GetReactionSummaryAsync(
        Guid messageId,
        ConversationParticipant participant,
        CancellationToken cancellationToken)
    {
        var userId = participant.UserId;

        var participantType = participant.Type;

        var membershipId =
            participant.BusinessMembershipId;

        var summary =
            await GetMessageReactions(messageId)
                .GroupBy(x => x.Emoji)
                .Select(group =>
                    new MessageReactionSummaryResponse
                    {
                        Emoji = group.Key,

                        Count = group.Count(),

                        IsMine = group.Any(x =>
                            x.UserId == userId &&
                            x.ParticipantType ==
                                participantType &&
                            x.BusinessMembershipId ==
                                membershipId)
                    })
                .ToListAsync(cancellationToken);

        return summary
            .OrderByDescending(x => x.Count)
            .ThenBy(
                x => x.Emoji,
                StringComparer.Ordinal)
            .ToArray();
    }
}