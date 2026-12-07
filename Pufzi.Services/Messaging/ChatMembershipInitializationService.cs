using System.Data;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;

namespace Pufzi.Services.Messaging;

public sealed class ChatMembershipInitializationService
{
    private readonly PufziDbContext _dbContext;
    private readonly IChatMembershipService _chatMembershipService;

    public ChatMembershipInitializationService(
        PufziDbContext dbContext,
        IChatMembershipService chatMembershipService)
    {
        _dbContext = dbContext;
        _chatMembershipService = chatMembershipService;
    }

    public async Task<int> InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        var businessIds = await _dbContext.Businesses
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var synchronizedBusinesses = 0;

        foreach (var businessId in businessIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using (
                var transaction =
                    await _dbContext.Database.BeginTransactionAsync(
                        IsolationLevel.ReadCommitted,
                        cancellationToken))
            {
                await _chatMembershipService
                    .SynchronizeBusinessAsync(
                        businessId,
                        cancellationToken);

                await transaction.CommitAsync(
                    cancellationToken);
            }

            _dbContext.ChangeTracker.Clear();

            synchronizedBusinesses++;
        }

        return synchronizedBusinesses;
    }
}