using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Storage;
using Pufzi.Services.Auth;
using Pufzi.Services.Messaging.Mapping;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class ConversationService : IConversationService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatAccessService _chatAccessService;
    private readonly IAuthSessionValidator _authSessionValidator;
    private readonly IChatOutboxWriter _chatOutboxWriter;
    private readonly IBlobStorageService _blobStorage;
    private readonly IChatMembershipService _chatMembershipService;

    public ConversationService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IAuthSessionValidator authSessionValidator,
        IChatOutboxWriter chatOutboxWriter,
        IBlobStorageService blobStorage,
        IChatMembershipService chatMembershipService)
    {
        _dbContext = dbContext;
        _chatAccessService = chatAccessService;
        _authSessionValidator = authSessionValidator;
        _chatOutboxWriter = chatOutboxWriter;
        _blobStorage = blobStorage;
        _chatMembershipService = chatMembershipService;
    }

    private async Task RequireActiveSessionAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var isActive =
            await _authSessionValidator.IsActiveAsync(
                actor.UserId,
                actor.SessionId,
                cancellationToken);

        if (!isActive)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare nu mai este activă.");
        }
    }

    private IQueryable<ConversationParticipant> GetActiveParticipants(Guid? conversationId = null)
    {
        return _dbContext.ConversationParticipants
            .Where(x =>
                (!conversationId.HasValue ||
                 x.ConversationId == conversationId.Value) &&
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

    private string? ResolveAvatarUrl(string? blobName)
    {
        return string.IsNullOrWhiteSpace(blobName)
            ? null
            : _blobStorage.GetPublicUrl(blobName);
    }

    private async Task<ConversationResponse>
        BuildConversationResponseAsync(
            ChatActorContext actor,
            Guid conversationId,
            CancellationToken cancellationToken)
    {
        var participant =
            await _chatAccessService.RequireConversationAccessAsync(
                actor,
                conversationId,
                cancellationToken);

        var conversation = await _dbContext.Conversations
            .AsNoTracking()
            .Include(x => x.Business)
            .Include(x => x.CustomerUser)
            .FirstAsync(
                x => x.Id == conversationId,
                cancellationToken);

        var visibleMessages = _dbContext.ChatMessages
            .AsNoTracking()
            .Where(x =>
                x.ConversationId == conversationId &&
                x.Sequence >= participant.VisibleFromSequence &&
                x.Sequence <= conversation.LastMessageSequence);

        var lastMessage = await visibleMessages
            .Include(x => x.SenderUser)
            .Include(x => x.Attachments)
            .OrderByDescending(x => x.Sequence)
            .FirstOrDefaultAsync(cancellationToken);

        var unreadCount = await visibleMessages
            .CountAsync(
                x =>
                    x.Sequence > participant.LastReadSequence &&
                    x.DeletedAt == null &&
                    !(
                        x.SenderUserId == participant.UserId &&
                        x.SenderType == participant.Type &&
                        x.SenderBusinessMembershipId ==
                            participant.BusinessMembershipId
                    ),
                cancellationToken);

        var participantCount =
            await GetActiveParticipants(conversationId)
                .CountAsync(cancellationToken);

        var canSendMessages = participantCount > 1;

        return ConversationMapper.Map(
            conversation,
            participant,
            lastMessage,
            unreadCount,
            participantCount,
            canSendMessages,
            ResolveAvatarUrl);
    }
}