using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Cleanup;

public sealed partial class ChatCleanupService
{
    public async Task<(
        int Deactivated,
        int Deleted)> CleanupWebPushSubscriptionsAsync(
            CancellationToken cancellationToken = default)
    {
        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var deactivated =
            await ProcessWebPushSubscriptionCandidatesAsync(
                GetInvalidActiveWebPushSubscriptions(nowUtc),
                permanentlyDelete: false,
                cancellationToken);

        var deleted =
            await ProcessWebPushSubscriptionCandidatesAsync(
                GetInactiveWebPushSubscriptions(nowUtc),
                permanentlyDelete: true,
                cancellationToken);

        return (
            deactivated,
            deleted);
    }

    private IQueryable<WebPushSubscription>
        GetInvalidActiveWebPushSubscriptions(
            DateTime nowUtc)
    {
        return _dbContext.WebPushSubscriptions
            .Where(x =>
                x.IsActive &&

                (
                    (
                        x.ExpiresAt != null &&
                        x.ExpiresAt <= nowUtc
                    ) ||

                    !x.User.IsActive ||

                    !x.User.EmailConfirmed ||

                    !_dbContext.RefreshTokens.Any(r =>
                        r.UserId == x.UserId &&
                        r.SessionId == x.SessionId &&
                        r.RevokedAt == null &&
                        r.ExpiresAt > nowUtc)
                ));
    }

    private IQueryable<WebPushSubscription>
        GetInactiveWebPushSubscriptions(
            DateTime nowUtc)
    {
        var cutoff =
            nowUtc.AddDays(
                -_options.InactiveWebPushSubscriptionRetentionDays);

        return _dbContext.WebPushSubscriptions
            .Where(x =>
                !x.IsActive &&

                x.DeactivatedAt != null &&
                x.DeactivatedAt <= cutoff &&

                !_dbContext.RefreshTokens.Any(r =>
                    r.UserId == x.UserId &&
                    r.SessionId == x.SessionId &&
                    r.RevokedAt == null &&
                    r.ExpiresAt > nowUtc) &&

                !_dbContext.WebPushDeliveries.Any(d =>
                    d.WebPushSubscriptionId == x.Id));
    }

    private async Task<int>
        ProcessWebPushSubscriptionCandidatesAsync(
            IQueryable<WebPushSubscription> candidates,
            bool permanentlyDelete,
            CancellationToken cancellationToken)
    {
        return await ExecuteBatchesAsync(
            async token =>
            {
                var subscriptions =
                    await candidates
                        .AsNoTracking()
                        .OrderBy(x => x.UpdatedAt)
                        .ThenBy(x => x.Id)
                        .Select(x => new
                        {
                            x.Id,
                            x.UserId
                        })
                        .Take(_options.BatchSize)
                        .ToListAsync(token);

                var affectedCount = 0;

                foreach (var subscription in subscriptions)
                {
                    token.ThrowIfCancellationRequested();

                    await using var transaction =
                        await _dbContext.Database
                            .BeginTransactionAsync(
                                IsolationLevel.ReadCommitted,
                                token);

                    var lockedUsers =
                        await _dbContext.Users
                            .FromSqlInterpolated(
                                $"""
                                SELECT *
                                FROM "Users"
                                WHERE "Id" = {subscription.UserId}
                                FOR UPDATE
                                """)
                            .AsNoTracking()
                            .ToListAsync(token);

                    if (lockedUsers.Count != 1)
                    {
                        continue;
                    }

                    var nowUtc =
                        _timeProvider.GetUtcNow().UtcDateTime;

                    var currentQuery =
                        (
                            permanentlyDelete
                                ? GetInactiveWebPushSubscriptions(
                                    nowUtc)
                                : GetInvalidActiveWebPushSubscriptions(
                                    nowUtc)
                        )
                        .Where(x =>
                            x.Id == subscription.Id &&
                            x.UserId == subscription.UserId);

                    if (permanentlyDelete)
                    {
                        affectedCount +=
                            await currentQuery.ExecuteDeleteAsync(
                                token);
                    }
                    else
                    {
                        affectedCount +=
                            await currentQuery.ExecuteUpdateAsync(
                                setters => setters
                                    .SetProperty(
                                        x => x.IsActive,
                                        false)
                                    .SetProperty(
                                        x => x.DeactivatedAt,
                                        (DateTime?)nowUtc)
                                    .SetProperty(
                                        x => x.UpdatedAt,
                                        nowUtc),
                                token);
                    }

                    await transaction.CommitAsync(token);
                }

                return affectedCount;
            },
            cancellationToken);
    }
}