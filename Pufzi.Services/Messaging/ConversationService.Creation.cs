using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class ConversationService
{
    public Task<ConversationResponse> GetOrCreateCustomerConversationAsync(
        ChatActorContext actor,
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.BusinessId.HasValue)
        {
            throw new UnauthorizedAccessException(
                "Operațiunea necesită un context de client.");
        }

        return GetOrCreateConversationCoreAsync(
            actor,
            businessId,
            actor.UserId,
            ConversationType.CustomerBusiness,
            cancellationToken);
    }

    public Task<ConversationResponse> GetOrCreateBusinessConversationAsync(
        ChatActorContext actor,
        Guid customerUserId,
         CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!actor.BusinessId.HasValue)
        {
            throw new UnauthorizedAccessException(
                "Operațiunea necesită un context de business.");
        }

        if (customerUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul clientului este invalid.",
                nameof(customerUserId));
        }

        if (customerUserId == actor.UserId)
        {
            throw new InvalidOperationException(
                "Nu poți iniția o conversație cu propriul cont.");
        }

        return GetOrCreateConversationCoreAsync(
            actor,
            actor.BusinessId.Value,
            customerUserId,
            ConversationType.CustomerBusiness,
            cancellationToken);
    }

    public Task<ConversationResponse> GetOrCreateTeamConversationAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!actor.BusinessId.HasValue)
        {
            throw new UnauthorizedAccessException(
                "Operațiunea necesită un context de business.");
        }

        return GetOrCreateConversationCoreAsync(
            actor,
            actor.BusinessId.Value,
            null,
            ConversationType.BusinessTeam,
            cancellationToken);
    }

    private async Task<ConversationResponse> GetOrCreateConversationCoreAsync(
        ChatActorContext actor,
        Guid businessId,
        Guid? customerUserId,
        ConversationType conversationType,
        CancellationToken cancellationToken)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul salonului este invalid.",
                nameof(businessId));
        }

        await RequireActiveSessionAsync(
            actor,
            cancellationToken);

        Guid conversationId;

        await using (
            var transaction =
                await _dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken))
        {
            await _chatMembershipService.LockBusinessAsync(
                businessId,
                cancellationToken);

            await RequireActiveSessionAsync(
                actor,
                cancellationToken);

            if (actor.BusinessId.HasValue)
            {
                if (actor.BusinessId.Value != businessId)
                {
                    throw new UnauthorizedAccessException(
                        "Contextul de business este invalid.");
                }

                await _chatAccessService
                    .RequireBusinessMembershipAsync(
                        actor,
                        cancellationToken);
            }

            if (conversationType ==
                ConversationType.BusinessTeam)
            {
                if (!actor.BusinessId.HasValue)
                {
                    throw new UnauthorizedAccessException(
                        "Channel-ul intern necesită un context de business.");
                }

                conversationId =
                    await _chatMembershipService
                        .EnsureTeamConversationAsync(
                            businessId,
                            cancellationToken);
            }
            else if (conversationType ==
                     ConversationType.CustomerBusiness)
            {
                conversationId =
                    await GetOrCreateCustomerConversationCoreAsync(
                        actor,
                        businessId,
                        customerUserId,
                        cancellationToken);
            }
            else
            {
                throw new ArgumentException(
                    "Tipul conversației este invalid.",
                    nameof(conversationType));
            }

            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }

        return await BuildConversationResponseAsync(
            actor,
            conversationId,
            cancellationToken);
    }

    private async Task<Guid> GetOrCreateCustomerConversationCoreAsync(
        ChatActorContext actor,
        Guid businessId,
        Guid? customerUserId,
        CancellationToken cancellationToken)
    {
        var business = await _dbContext.Businesses
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == businessId,
                cancellationToken)
            ?? throw new KeyNotFoundException(
                "Salonul nu a fost găsit.");

        var conversation =
            await _dbContext.Conversations
                .SingleOrDefaultAsync(
                    x =>
                        x.BusinessId == businessId &&
                        x.Type ==
                            ConversationType.CustomerBusiness &&
                        x.CustomerUserId == customerUserId,
                    cancellationToken);

        var isNewConversation = conversation is null;

        await ValidateCustomerConversationAsync(
            actor,
            business,
            customerUserId,
            isNewConversation,
            cancellationToken);

        var nowUtc = DateTime.UtcNow;

        if (conversation is null)
        {
            conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                Type = ConversationType.CustomerBusiness,
                CustomerUserId = customerUserId,
                LastMessageSequence = 0,
                LastMessageAt = null,
                CreatedAt = nowUtc,
                UpdatedAt = nowUtc
            };

            _dbContext.Conversations.Add(conversation);
        }

        await EnsureCustomerParticipantAsync(
            conversation,
            nowUtc,
            cancellationToken);

        if (isNewConversation)
        {
            _chatOutboxWriter.Enqueue(
                new ChatOutboxWriteRequest
                {
                    ConversationId = conversation.Id,
                    Type = ChatEventType.ConversationCreated
                });
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        if (isNewConversation)
        {
            await _chatMembershipService
                .SynchronizeConversationAsync(
                    businessId,
                    conversation.Id,
                    cancellationToken);
        }

        return conversation.Id;
    }

    private async Task ValidateCustomerConversationAsync(
        ChatActorContext actor,
        Business business,
        Guid? customerUserId,
        bool isNewConversation,
        CancellationToken cancellationToken)
    {
        if (!customerUserId.HasValue ||
            customerUserId.Value == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul clientului este invalid.");
        }

        var customerExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.Id == customerUserId.Value &&
                    x.IsActive &&
                    x.EmailConfirmed,
                cancellationToken);

        if (!customerExists)
        {
            throw new KeyNotFoundException(
                "Clientul nu a fost găsit.");
        }

        if (!actor.BusinessId.HasValue)
        {
            if (customerUserId.Value != actor.UserId)
            {
                throw new UnauthorizedAccessException(
                    "Nu poți crea conversații pentru alți clienți.");
            }

            if (isNewConversation && !business.IsPublished)
            {
                throw new KeyNotFoundException(
                    "Salonul nu este disponibil.");
            }
        }
        else if (isNewConversation)
        {
            var canStart =
                await _chatAccessService
                    .CanStartCustomerConversationAsync(
                        actor,
                        customerUserId.Value,
                        cancellationToken);

            if (!canStart)
            {
                throw new InvalidOperationException(
                    "Clientul nu este eligibil pentru inițierea conversației.");
            }
        }
    }

    private async Task EnsureCustomerParticipantAsync(
        Conversation conversation,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (conversation.Type !=
                ConversationType.CustomerBusiness ||
            !conversation.CustomerUserId.HasValue ||
            conversation.CustomerUserId.Value == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Conversația nu are un client valid.");
        }

        var customerUserId =
            conversation.CustomerUserId.Value;

        var participant =
            await _dbContext.ConversationParticipants
                .SingleOrDefaultAsync(
                    x =>
                        x.ConversationId == conversation.Id &&
                        x.Type == ChatParticipantType.Customer &&
                        x.UserId == customerUserId &&
                        x.BusinessMembershipId == null,
                    cancellationToken);

        if (participant is not null)
        {
            return;
        }

        participant = new ConversationParticipant
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            UserId = customerUserId,
            Type = ChatParticipantType.Customer,
            BusinessMembershipId = null,
            IsActive = true,
            IsMuted = false,
            IsArchived = false,
            VisibleFromSequence = 1,
            LastReadSequence = 0,
            LastReadAt = null,
            JoinedAt = nowUtc,
            LeftAt = null,
            UpdatedAt = nowUtc
        };

        _dbContext.ConversationParticipants.Add(
            participant);
    }
}