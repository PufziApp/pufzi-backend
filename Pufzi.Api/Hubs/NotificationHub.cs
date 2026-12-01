using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pufzi.Services.Auth;

namespace Pufzi.Api.Hubs;

/// <summary>
/// Gestionează conexiunile în timp real pentru
/// sesiunile autentificate ale utilizatorilor.
/// </summary>
[Authorize]
public sealed class NotificationHub
    : Hub<INotificationHubClient>
{
    private readonly IAuthSessionValidator
        _sessionValidator;

    public NotificationHub(
        IAuthSessionValidator sessionValidator)
    {
        _sessionValidator = sessionValidator;
    }

    public override async Task OnConnectedAsync()
    {
        var userIdClaim =
            Context.User?.FindFirst("sub")?.Value;

        var sessionIdClaim =
            Context.User?.FindFirst("sid")?.Value;

        if (!Guid.TryParse(
                userIdClaim,
                out var userId) ||
            userId == Guid.Empty ||
            !Guid.TryParse(
                sessionIdClaim,
                out var sessionId) ||
            sessionId == Guid.Empty)
        {
            Context.Abort();

            return;
        }

        var isActive =
            await _sessionValidator.IsActiveAsync(
                userId,
                sessionId,
                Context.ConnectionAborted);

        if (!isActive)
        {
            Context.Abort();

            return;
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            NotificationSessionGroup.GetName(
                userId,
                sessionId),
            Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }
}