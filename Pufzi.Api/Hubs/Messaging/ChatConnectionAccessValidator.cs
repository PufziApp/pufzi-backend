using Pufzi.Data.Database.Entities;
using Pufzi.Services.Auth;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConnectionAccessValidator
{
    private readonly IAuthSessionValidator
        _authSessionValidator;

    private readonly IChatAccessService
        _chatAccessService;

    public ChatConnectionAccessValidator(
        IAuthSessionValidator authSessionValidator,
        IChatAccessService chatAccessService)
    {
        _authSessionValidator = authSessionValidator;
        _chatAccessService = chatAccessService;
    }

    public async Task<bool> IsConnectionActiveAsync(
        ChatConnectionIdentity identity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);

        if (identity.BusinessId.HasValue !=
            identity.BusinessMembershipId.HasValue)
        {
            return false;
        }

        if (!identity.BusinessId.HasValue)
        {
            return await _authSessionValidator
                .IsActiveAsync(
                    identity.UserId,
                    identity.SessionId,
                    cancellationToken);
        }

        try
        {
            var membership =
                await _chatAccessService
                    .RequireBusinessMembershipAsync(
                        identity.ToActorContext(),
                        cancellationToken);

            return membership.Id ==
                       identity.BusinessMembershipId &&
                   membership.BusinessId ==
                       identity.BusinessId &&
                   membership.UserId ==
                       identity.UserId;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    public async Task<ConversationParticipant?>
        GetAuthorizedParticipantAsync(
            ChatConnectionIdentity identity,
            Guid conversationId,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);

        if (conversationId == Guid.Empty)
        {
            return null;
        }

        try
        {
            var participant =
                await _chatAccessService
                    .RequireConversationAccessAsync(
                        identity.ToActorContext(),
                        conversationId,
                        cancellationToken);

            if (participant.ConversationId !=
                    conversationId ||
                participant.UserId != identity.UserId ||
                participant.BusinessMembershipId !=
                    identity.BusinessMembershipId ||
                !participant.IsActive ||
                participant.LeftAt.HasValue)
            {
                return null;
            }

            return participant;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    public async Task<bool> IsSubscriptionActiveAsync(
        ChatConnectionIdentity identity,
        ChatConversationSubscription subscription,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        var participant =
            await GetAuthorizedParticipantAsync(
                identity,
                subscription.ConversationId,
                cancellationToken);

        return participant is not null &&
               MatchesSubscription(
                   participant,
                   subscription);
    }

    public static bool MatchesSubscription(
        ConversationParticipant participant,
        ChatConversationSubscription subscription)
    {
        return participant.ConversationId ==
                   subscription.ConversationId &&
               participant.Id ==
                   subscription.ParticipantId &&
               participant.JoinedAt ==
                   subscription.ParticipantJoinedAt &&
               participant.VisibleFromSequence ==
                   subscription.VisibleFromSequence;
    }
}