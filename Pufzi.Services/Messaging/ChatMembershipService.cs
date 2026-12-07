using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed class ChatMembershipService : IChatMembershipService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatOutboxWriter _chatOutboxWriter;

    public ChatMembershipService(
        PufziDbContext dbContext,
        IChatOutboxWriter chatOutboxWriter)
    {
        _dbContext = dbContext;
        _chatOutboxWriter = chatOutboxWriter;
    }

    public async Task LockBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        RequireActiveTransaction();

        if (businessId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul salonului este invalid.",
                nameof(businessId));
        }

        var businesses = await _dbContext.Businesses
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM "Businesses"
                WHERE "Id" = {businessId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (businesses.Count == 0)
        {
            throw new KeyNotFoundException(
                "Salonul nu a fost găsit.");
        }
    }

    public async Task<Guid> EnsureTeamConversationAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        RequireActiveTransaction();

        await LockBusinessAsync(
            businessId,
            cancellationToken);

        var conversation =
            await EnsureTeamConversationCoreAsync(
                businessId,
                cancellationToken);

        return conversation.Id;
    }

    public async Task SynchronizeMembershipAsync(
        BusinessMembership membership,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(membership);

        RequireActiveTransaction();

        if (membership.Id == Guid.Empty ||
            membership.BusinessId == Guid.Empty ||
            membership.UserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Datele membership-ului sunt invalide.",
                nameof(membership));
        }

        await LockBusinessAsync(
            membership.BusinessId,
            cancellationToken);

        var persistedMembership =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x =>
                        x.Id == membership.Id &&
                        x.BusinessId == membership.BusinessId &&
                        x.UserId == membership.UserId,
                    cancellationToken);

        if (persistedMembership is null)
        {
            throw new KeyNotFoundException(
                "Membership-ul nu a fost găsit.");
        }

        if (persistedMembership.IsActive != membership.IsActive ||
            persistedMembership.RemovedAt != membership.RemovedAt ||
            persistedMembership.Role != membership.Role)
        {
            throw new InvalidOperationException(
                "Membership-ul trebuie salvat înainte de sincronizarea Messaging.");
        }

        var isEligible =
            await IsMembershipEligibleAsync(
                persistedMembership,
                cancellationToken);

        if (isEligible)
        {
            await EnsureTeamConversationCoreAsync(
                membership.BusinessId,
                cancellationToken);
        }

        var conversations =
            await LockConversationsAsync(
                membership.BusinessId,
                cancellationToken);

        var participants =
            await _dbContext.ConversationParticipants
                .Where(x =>
                    x.Type == ChatParticipantType.BusinessMember &&
                    x.BusinessMembershipId == membership.Id &&
                    x.Conversation.BusinessId ==
                        membership.BusinessId)
                .ToListAsync(cancellationToken);

        var participantsByConversation = participants
            .ToDictionary(x => x.ConversationId);

        var nowUtc = DateTime.UtcNow;

        foreach (var conversation in conversations)
        {
            participantsByConversation.TryGetValue(
                conversation.Id,
                out var participant);

            SynchronizeParticipant(
                conversation,
                persistedMembership,
                participant,
                isEligible,
                nowUtc);
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task SynchronizeBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        RequireActiveTransaction();

        await LockBusinessAsync(
            businessId,
            cancellationToken);

        await EnsureTeamConversationCoreAsync(
            businessId,
            cancellationToken);

        var conversations =
            await LockConversationsAsync(
                businessId,
                cancellationToken);

        var memberships =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Include(x => x.User)
                .Where(x => x.BusinessId == businessId)
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken);

        var eligibleMemberships = memberships
            .Where(x =>
                IsMembershipStateEligible(x) &&
                x.User.IsActive &&
                x.User.EmailConfirmed)
            .ToDictionary(x => x.Id);

        var participants =
            await _dbContext.ConversationParticipants
                .Where(x =>
                    x.Type == ChatParticipantType.BusinessMember &&
                    x.Conversation.BusinessId == businessId)
                .ToListAsync(cancellationToken);

        var participantsByConversation = participants
            .ToLookup(x => x.ConversationId);

        var nowUtc = DateTime.UtcNow;

        foreach (var conversation in conversations)
        {
            var conversationParticipants =
                participantsByConversation[conversation.Id]
                    .ToDictionary(
                        x => x.BusinessMembershipId!.Value);

            foreach (var participant
                in conversationParticipants.Values)
            {
                if (!eligibleMemberships.TryGetValue(
                        participant.BusinessMembershipId!.Value,
                        out var membership) ||
                    membership.UserId != participant.UserId)
                {
                    DeactivateParticipant(
                        participant,
                        nowUtc);
                }
            }

            foreach (var membership
                in eligibleMemberships.Values)
            {
                conversationParticipants.TryGetValue(
                    membership.Id,
                    out var participant);

                SynchronizeParticipant(
                    conversation,
                    membership,
                    participant,
                    true,
                    nowUtc);
            }
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    public async Task SynchronizeConversationAsync(
        Guid businessId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        RequireActiveTransaction();

        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }

        await LockBusinessAsync(
            businessId,
            cancellationToken);

        var conversations = await _dbContext.Conversations
            .FromSqlInterpolated(
                $"""
            SELECT *
            FROM "Conversations"
            WHERE "Id" = {conversationId}
              AND "BusinessId" = {businessId}
            FOR UPDATE
            """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var conversation = conversations.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");

        var memberships = await _dbContext.BusinessMemberships
            .AsNoTracking()
            .Where(x =>
                x.BusinessId == businessId &&
                x.IsActive &&
                x.RemovedAt == null &&
                x.User.IsActive &&
                x.User.EmailConfirmed &&
                (
                    x.Role == BusinessRole.Owner ||
                    x.Role == BusinessRole.Receptionist ||
                    x.Role == BusinessRole.Groomer
                ))
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var eligibleMemberships = memberships
            .ToDictionary(x => x.Id);

        var participants =
            await _dbContext.ConversationParticipants
                .Where(x =>
                    x.ConversationId == conversationId &&
                    x.Type == ChatParticipantType.BusinessMember)
                .ToListAsync(cancellationToken);

        var participantsByMembership = participants
            .ToDictionary(
                x => x.BusinessMembershipId!.Value);

        var nowUtc = DateTime.UtcNow;

        foreach (var participant in participants)
        {
            if (!eligibleMemberships.TryGetValue(
                    participant.BusinessMembershipId!.Value,
                    out var membership) ||
                membership.UserId != participant.UserId)
            {
                DeactivateParticipant(
                    participant,
                    nowUtc);
            }
        }

        foreach (var membership in memberships)
        {
            participantsByMembership.TryGetValue(
                membership.Id,
                out var participant);

            SynchronizeParticipant(
                conversation,
                membership,
                participant,
                true,
                nowUtc);
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    private async Task<Conversation> EnsureTeamConversationCoreAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var conversation =
            await _dbContext.Conversations
                .SingleOrDefaultAsync(
                    x =>
                        x.BusinessId == businessId &&
                        x.Type == ConversationType.BusinessTeam,
                    cancellationToken);

        if (conversation is not null)
        {
            return conversation;
        }

        var nowUtc = DateTime.UtcNow;

        conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            Type = ConversationType.BusinessTeam,
            CustomerUserId = null,
            LastMessageSequence = 0,
            LastMessageAt = null,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc
        };

        _dbContext.Conversations.Add(conversation);

        var memberships =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Where(x =>
                    x.BusinessId == businessId &&
                    x.IsActive &&
                    x.RemovedAt == null &&
                    x.User.IsActive &&
                    x.User.EmailConfirmed &&
                    (
                        x.Role == BusinessRole.Owner ||
                        x.Role == BusinessRole.Receptionist ||
                        x.Role == BusinessRole.Groomer
                    ))
                .ToListAsync(cancellationToken);

        foreach (var membership in memberships)
        {
            CreateParticipant(
                conversation,
                membership,
                nowUtc);
        }

        _chatOutboxWriter.Enqueue(
            new ChatOutboxWriteRequest
            {
                ConversationId = conversation.Id,
                Type = ChatEventType.ConversationCreated
            });

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        return conversation;
    }

    private async Task<List<Conversation>> LockConversationsAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Conversations
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM "Conversations"
                WHERE "BusinessId" = {businessId}
                ORDER BY "Id"
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> IsMembershipEligibleAsync(
        BusinessMembership membership,
        CancellationToken cancellationToken)
    {
        if (!IsMembershipStateEligible(membership))
        {
            return false;
        }

        return await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.Id == membership.UserId &&
                    x.IsActive &&
                    x.EmailConfirmed,
                cancellationToken);
    }

    private static bool IsMembershipStateEligible(
        BusinessMembership membership)
    {
        return membership.IsActive &&
               membership.RemovedAt == null &&
               (
                   membership.Role == BusinessRole.Owner ||
                   membership.Role == BusinessRole.Receptionist ||
                   membership.Role == BusinessRole.Groomer
               );
    }

    private void SynchronizeParticipant(
        Conversation conversation,
        BusinessMembership membership,
        ConversationParticipant? participant,
        bool isEligible,
        DateTime nowUtc)
    {
        if (participant is not null &&
            (
                participant.ConversationId != conversation.Id ||
                participant.BusinessMembershipId != membership.Id ||
                participant.UserId != membership.UserId ||
                participant.Type != ChatParticipantType.BusinessMember
            ))
        {
            throw new InvalidOperationException(
                "Participantul Messaging nu corespunde membership-ului.");
        }

        if (!isEligible)
        {
            if (participant is not null)
            {
                DeactivateParticipant(
                    participant,
                    nowUtc);
            }

            return;
        }

        if (participant is null)
        {
            CreateParticipant(
                conversation,
                membership,
                nowUtc);

            return;
        }

        if (participant.IsActive &&
            participant.LeftAt == null)
        {
            return;
        }

        ReactivateParticipant(
            conversation,
            participant,
            nowUtc);
    }

    private void CreateParticipant(
        Conversation conversation,
        BusinessMembership membership,
        DateTime nowUtc)
    {
        var visibleFromSequence =
            GetVisibleFromSequence(conversation);

        var participant = new ConversationParticipant
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            UserId = membership.UserId,
            Type = ChatParticipantType.BusinessMember,
            BusinessMembershipId = membership.Id,
            IsActive = true,
            IsMuted = false,
            IsArchived = false,
            VisibleFromSequence = visibleFromSequence,
            LastReadSequence = visibleFromSequence - 1,
            LastReadAt = null,
            JoinedAt = nowUtc,
            LeftAt = null,
            UpdatedAt = nowUtc
        };

        _dbContext.ConversationParticipants.Add(
            participant);
    }

    private static void ReactivateParticipant(
        Conversation conversation,
        ConversationParticipant participant,
        DateTime nowUtc)
    {
        participant.IsActive = true;
        participant.LeftAt = null;
        participant.JoinedAt = nowUtc;
        participant.UpdatedAt = nowUtc;
        participant.LastReadAt = null;

        participant.VisibleFromSequence =
            GetVisibleFromSequence(conversation);

        if (conversation.Type ==
            ConversationType.BusinessTeam)
        {
            participant.LastReadSequence =
                participant.VisibleFromSequence - 1;
        }
        else
        {
            participant.LastReadSequence = Math.Clamp(
                participant.LastReadSequence,
                0L,
                conversation.LastMessageSequence);
        }
    }

    private void DeactivateParticipant(
        ConversationParticipant participant,
        DateTime nowUtc)
    {
        if (!participant.IsActive &&
            participant.LeftAt.HasValue)
        {
            return;
        }

        participant.IsActive = false;
        participant.LeftAt = nowUtc;
        participant.UpdatedAt = nowUtc;

        _chatOutboxWriter.Enqueue(
            new ChatOutboxWriteRequest
            {
                ConversationId = participant.ConversationId,
                Type = ChatEventType.ConversationAccessRevoked,
                Data = new Dictionary<string, string>
                {
                    ["participantId"] =
                        participant.Id.ToString(),

                    ["userId"] =
                        participant.UserId.ToString(),

                    ["businessMembershipId"] =
                        participant.BusinessMembershipId!
                            .Value.ToString(),

                    ["revokedAt"] =
                        nowUtc.ToString("O")
                }
            });
    }

    private static long GetVisibleFromSequence(
        Conversation conversation)
    {
        return conversation.Type ==
            ConversationType.BusinessTeam
                ? checked(conversation.LastMessageSequence + 1)
                : 1L;
    }

    private void RequireActiveTransaction()
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Sincronizarea Messaging necesită o tranzacție activă.");
        }
    }
}