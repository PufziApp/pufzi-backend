using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Auth;
using Pufzi.Services.Businesses;

namespace Pufzi.Services.Messaging;

public sealed class ChatAccessService : IChatAccessService
{
    private readonly PufziDbContext _dbContext;
    private readonly IBusinessAccessService _businessAccessService;
    private readonly IAuthSessionValidator _authSessionValidator;

    public ChatAccessService(
        PufziDbContext dbContext,
        IBusinessAccessService businessAccessService,
        IAuthSessionValidator authSessionValidator)
    {
        _dbContext = dbContext;
        _businessAccessService = businessAccessService;
        _authSessionValidator = authSessionValidator;
    }

    public async Task<BusinessMembership> RequireBusinessMembershipAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken = default)
    {
        await RequireActiveSessionAsync(
            actor,
            cancellationToken);

        return await RequireBusinessMembershipCoreAsync(
            actor,
            cancellationToken);
    }

    public async Task<ConversationParticipant> RequireConversationAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        await RequireActiveSessionAsync(
            actor,
            cancellationToken);

        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }

        var query = _dbContext.ConversationParticipants
            .AsNoTracking()
            .Include(x => x.Conversation)
            .Where(x =>
                x.ConversationId == conversationId &&
                x.UserId == actor.UserId &&
                x.IsActive &&
                x.LeftAt == null);

        ConversationParticipant? participant;

        if (actor.BusinessId.HasValue)
        {
            var membership =
                await RequireBusinessMembershipCoreAsync(
                    actor,
                    cancellationToken);

            participant = await query
                .FirstOrDefaultAsync(
                    x =>
                        x.Type == ChatParticipantType.BusinessMember &&
                        x.BusinessMembershipId == membership.Id &&
                        x.Conversation.BusinessId == membership.BusinessId &&
                        (
                            x.Conversation.Type ==
                                ConversationType.CustomerBusiness ||
                            x.Conversation.Type ==
                                ConversationType.BusinessTeam
                        ) &&
                        x.BusinessMembership != null &&
                        x.BusinessMembership.IsActive &&
                        x.BusinessMembership.RemovedAt == null &&
                        x.BusinessMembership.UserId == actor.UserId &&
                        x.BusinessMembership.BusinessId ==
                            membership.BusinessId &&
                        (
                            x.BusinessMembership.Role == BusinessRole.Owner ||
                            x.BusinessMembership.Role == BusinessRole.Receptionist ||
                            x.BusinessMembership.Role == BusinessRole.Groomer
                        ),
                    cancellationToken);
        }
        else
        {
            participant = await query
                .FirstOrDefaultAsync(
                    x =>
                        x.Type == ChatParticipantType.Customer &&
                        x.BusinessMembershipId == null &&
                        x.Conversation.Type ==
                            ConversationType.CustomerBusiness &&
                        x.Conversation.CustomerUserId == actor.UserId,
                    cancellationToken);
        }

        if (participant is null)
        {
            throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");
        }

        return participant;
    }

    public async Task<ChatMessage> RequireMessageAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        var participant =
            await RequireConversationAccessAsync(
                actor,
                conversationId,
                cancellationToken);

        if (messageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului este invalid.",
                nameof(messageId));
        }

        var message = await _dbContext.ChatMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == messageId &&
                    x.ConversationId == conversationId &&
                    x.Sequence >= participant.VisibleFromSequence,
                cancellationToken);

        if (message is null)
        {
            throw new KeyNotFoundException(
                "Mesajul nu a fost găsit.");
        }

        return message;
    }

    public async Task<ChatMessageAttachment> RequireAttachmentAccessAsync(
        ChatActorContext actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var participant =
            await RequireConversationAccessAsync(
                actor,
                conversationId,
                cancellationToken);

        if (attachmentId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul atașamentului este invalid.",
                nameof(attachmentId));
        }

        var attachment = await _dbContext.ChatMessageAttachments
            .AsNoTracking()
            .Include(x => x.ChatMessage)
            .FirstOrDefaultAsync(
                x =>
                    x.Id == attachmentId &&
                    x.ConversationId == conversationId,
                cancellationToken);

        if (attachment is null)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
        }

        if (attachment.ChatMessageId.HasValue)
        {
            var message = attachment.ChatMessage;

            if (message is null ||
                message.ConversationId != conversationId ||
                message.Sequence < participant.VisibleFromSequence ||
                message.DeletedAt.HasValue ||
                attachment.Status != ChatAttachmentStatus.Ready ||
                attachment.DeletedAt.HasValue ||
                attachment.BlobDeletedAt.HasValue)
            {
                throw new KeyNotFoundException(
                    "Atașamentul nu a fost găsit.");
            }

            return attachment;
        }

        var isOwner =
            attachment.UploadedByUserId == participant.UserId &&
            attachment.UploadedByType == participant.Type &&
            attachment.UploadedByBusinessMembershipId ==
                participant.BusinessMembershipId &&
            attachment.CreatedAt >= participant.JoinedAt;

        if (!isOwner)
        {
            throw new KeyNotFoundException(
                "Atașamentul nu a fost găsit.");
        }

        return attachment;
    }

    public async Task<bool> CanStartCustomerConversationAsync(
        ChatActorContext actor,
        Guid customerUserId,
        CancellationToken cancellationToken = default)
    {
        var membership =
            await RequireBusinessMembershipAsync(
                actor,
                cancellationToken);

        if (customerUserId == Guid.Empty ||
            customerUserId == actor.UserId)
        {
            return false;
        }

        var businessId = membership.BusinessId;

        return await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user =>
                    user.Id == customerUserId &&
                    user.IsActive &&
                    user.EmailConfirmed &&
                    _dbContext.Bookings.Any(
                        booking =>
                            booking.UserId == user.Id &&
                            booking.BusinessId == businessId &&
                            (
                                booking.Status == BookingStatus.Pending ||
                                booking.Status == BookingStatus.Confirmed ||
                                booking.Status == BookingStatus.Completed
                            )),
                cancellationToken);
    }

    private async Task RequireActiveSessionAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.UserId == Guid.Empty ||
            actor.SessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare este invalidă.");
        }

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

    private async Task<BusinessMembership> RequireBusinessMembershipCoreAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken)
    {
        if (!actor.BusinessId.HasValue ||
            actor.BusinessId.Value == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Operațiunea necesită un context de business valid.");
        }

        var membership =
            await _businessAccessService.RequireRoleAsync(
                actor.UserId,
                actor.BusinessId.Value,
                cancellationToken,
                BusinessRole.Owner,
                BusinessRole.Receptionist,
                BusinessRole.Groomer);

        var currentMembership =
            await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Include(x => x.Business)
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == membership.Id &&
                        x.UserId == actor.UserId &&
                        x.BusinessId == actor.BusinessId.Value &&
                        x.IsActive &&
                        x.RemovedAt == null &&
                        (
                            x.Role == BusinessRole.Owner ||
                            x.Role == BusinessRole.Receptionist ||
                            x.Role == BusinessRole.Groomer
                        ),
                    cancellationToken);

        if (currentMembership is null)
        {
            throw new UnauthorizedAccessException(
                "Nu ai acces la acest salon.");
        }

        return currentMembership;
    }
}