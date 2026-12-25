using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Infrastructure.Storage;
using Pufzi.Services.Auth;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatReadStateService : IChatReadStateService
{
    private readonly PufziDbContext _dbContext;
    private readonly IAuthSessionValidator _authSessionValidator;
    private readonly IChatAccessService _chatAccessService;
    private readonly IChatMembershipService _chatMembershipService;
    private readonly IChatOutboxWriter _chatOutboxWriter;
    private readonly IBlobStorageService _blobStorage;

    public ChatReadStateService(
        PufziDbContext dbContext,
        IChatAccessService chatAccessService,
        IChatMembershipService chatMembershipService,
        IChatOutboxWriter chatOutboxWriter,
        IBlobStorageService blobStorage,
        IAuthSessionValidator authSessionValidator)
    {
        _dbContext = dbContext;
        _chatAccessService = chatAccessService;
        _chatMembershipService = chatMembershipService;
        _chatOutboxWriter = chatOutboxWriter;
        _blobStorage = blobStorage;
        _authSessionValidator = authSessionValidator;
    }

    private string? ResolveAvatarUrl(string? blobName)
    {
        return string.IsNullOrWhiteSpace(blobName)
            ? null
            : _blobStorage.GetPublicUrl(blobName);
    }

    private static void ValidateConversationId(
        Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }
    }

    private IQueryable<ConversationParticipant>
        GetActiveParticipants()
    {
        return _dbContext.ConversationParticipants
            .AsNoTracking()
            .Where(x =>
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
                        x.Type ==
                            ChatParticipantType.BusinessMember &&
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

    private IQueryable<ChatMessage> GetUnreadMessages(
        Conversation conversation,
        ConversationParticipant participant)
    {
        return _dbContext.ChatMessages
            .AsNoTracking()
            .Where(x =>
                x.ConversationId == conversation.Id &&

                x.Sequence >=
                    participant.VisibleFromSequence &&

                x.Sequence <=
                    conversation.LastMessageSequence &&

                x.Sequence >
                    participant.LastReadSequence &&

                x.DeletedAt == null &&

                !(
                    x.SenderUserId == participant.UserId &&

                    x.SenderType == participant.Type &&

                    x.SenderBusinessMembershipId ==
                        participant.BusinessMembershipId
                ));
    }
}