using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Pufzi.Api.Hubs;

/// <summary>
/// Gestionează conexiunile în timp real pentru
/// notificările utilizatorilor autentificați.
/// </summary>
[Authorize]
public sealed class NotificationHub
    : Hub<INotificationHubClient>
{
    public override async Task OnConnectedAsync()
    {
        if (string.IsNullOrWhiteSpace(Context.UserIdentifier))
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }
}