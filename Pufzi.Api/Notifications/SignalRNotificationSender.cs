using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pufzi.Api.Hubs;
using Pufzi.Data.Database;
using Pufzi.Services.Notifications;

namespace Pufzi.Api.Notifications;

/// <summary>
/// Transmite evenimentele SignalR exclusiv
/// către grupurile sesiunilor active.
/// </summary>
public sealed class SignalRNotificationSender
    : INotificationRealtimeSender
{
    private readonly IHubContext<
        NotificationHub,
        INotificationHubClient> _hubContext;

    private readonly IServiceScopeFactory
        _scopeFactory;

    public SignalRNotificationSender(
        IHubContext<
            NotificationHub,
            INotificationHubClient> hubContext,
        IServiceScopeFactory scopeFactory)
    {
        _hubContext = hubContext;

        _scopeFactory = scopeFactory;
    }

    public async Task SendNotificationReceivedAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul notificării este invalid.",
                nameof(notificationId));
        }

        var groups = await GetActiveGroupsAsync(
            userId,
            cancellationToken);

        if (groups.Count == 0)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        await _hubContext.Clients
            .Groups(groups)
            .NotificationReceived(notificationId);
    }

    public async Task SendUnreadCountChangedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        var groups = await GetActiveGroupsAsync(
            userId,
            cancellationToken);

        if (groups.Count == 0)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        await _hubContext.Clients
            .Groups(groups)
            .UnreadCountChanged();
    }

    private async Task<List<string>> GetActiveGroupsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var scope =
            _scopeFactory.CreateAsyncScope();

        var dbContext =
            scope.ServiceProvider
                .GetRequiredService<PufziDbContext>();

        var nowUtc = DateTime.UtcNow;

        var sessionIds =
            await dbContext.RefreshTokens
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    x.SessionId != Guid.Empty &&
                    x.RevokedAt == null &&
                    x.ExpiresAt > nowUtc &&
                    x.User.IsActive &&
                    x.User.EmailConfirmed)
                .Select(x => x.SessionId)
                .Distinct()
                .ToListAsync(cancellationToken);

        return sessionIds
            .Select(sessionId =>
                NotificationSessionGroup.GetName(
                    userId,
                    sessionId))
            .ToList();
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul utilizatorului este invalid.",
                nameof(userId));
        }
    }
}