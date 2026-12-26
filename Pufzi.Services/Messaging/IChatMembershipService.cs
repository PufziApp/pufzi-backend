using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging;

public interface IChatMembershipService
{
    Task LockBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<Guid> EnsureTeamConversationAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task SynchronizeMembershipAsync(
        BusinessMembership membership,
        CancellationToken cancellationToken = default);

    Task SynchronizeBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task SynchronizeConversationAsync(
        Guid businessId,
        Guid conversationId,
        CancellationToken cancellationToken = default);
}