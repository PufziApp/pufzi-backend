using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Storage;
using Pufzi.Services.Messaging.Outbox;
using Pufzi.Services.Messaging.Security;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService : IMessageService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatAccessService _chatAccessService;
    private readonly IChatMembershipService _chatMembershipService;
    private readonly IChatOutboxWriter _chatOutboxWriter;
    private readonly IBlobStorageService _blobStorage;
    private readonly IChatRateLimitService _chatRateLimitService;

    public MessageService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IChatMembershipService chatMembershipService,
        IChatOutboxWriter chatOutboxWriter,
        IBlobStorageService blobStorage,
        IChatRateLimitService chatRateLimitService)
    {
        _dbContext = dbContext;
        _chatAccessService = chatAccessService;
        _chatMembershipService = chatMembershipService;
        _chatOutboxWriter = chatOutboxWriter;
        _blobStorage = blobStorage;
        _chatRateLimitService = chatRateLimitService;
    }

    private string? ResolveAvatarUrl(string? blobName)
    {
        return string.IsNullOrWhiteSpace(blobName)
            ? null
            : _blobStorage.GetPublicUrl(blobName);
    }

    private IQueryable<ConversationParticipant>
        GetActiveParticipants(Guid conversationId)
    {
        return _dbContext.ConversationParticipants
            .AsNoTracking()
            .Where(x =>
                x.ConversationId == conversationId &&
                x.IsActive &&
                x.LeftAt == null &&
                x.User.IsActive &&
                x.User.EmailConfirmed &&
                (
                    (
                        x.Type == ChatParticipantType.Customer &&
                        x.BusinessMembershipId == null &&
                        x.Conversation.Type ==
                            ConversationType.CustomerBusiness &&
                        x.Conversation.CustomerUserId == x.UserId
                    ) ||
                    (
                        x.Type == ChatParticipantType.BusinessMember &&
                        x.BusinessMembership != null &&
                        x.BusinessMembership.IsActive &&
                        x.BusinessMembership.RemovedAt == null &&
                        x.BusinessMembership.UserId == x.UserId &&
                        x.BusinessMembership.BusinessId ==
                            x.Conversation.BusinessId &&
                        (
                            x.BusinessMembership.Role ==
                                BusinessRole.Owner ||
                            x.BusinessMembership.Role ==
                                BusinessRole.Receptionist ||
                            x.BusinessMembership.Role ==
                                BusinessRole.Groomer
                        )
                    )
                ));
    }

    private IQueryable<ChatMessage> GetVisibleMessages(
        Conversation conversation,
        ConversationParticipant participant)
    {
        return _dbContext.ChatMessages
            .AsNoTracking()
            .Where(x =>
                x.ConversationId == conversation.Id &&
                x.Sequence >= participant.VisibleFromSequence &&
                x.Sequence <= conversation.LastMessageSequence);
    }

    private static IQueryable<ChatMessage> IncludeMessageDetails(
        IQueryable<ChatMessage> query)
    {
        return query
            .Include(x => x.SenderUser)
            .Include(x => x.SenderBusinessMembership)
            .Include(x => x.Attachments)
            .Include(x => x.Reactions)
            .Include(x => x.ReplyToMessage)
                .ThenInclude(x => x!.SenderUser)
            .Include(x => x.ReplyToMessage)
                .ThenInclude(x => x!.Attachments)
            .AsSplitQuery();
    }

    private async Task<bool> CanSendMessagesAsync(
        ConversationParticipant participant,
        CancellationToken cancellationToken)
    {
        return await GetActiveParticipants(
                participant.ConversationId)
            .AnyAsync(
                x => x.Id != participant.Id,
                cancellationToken);
    }
}