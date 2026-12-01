using Microsoft.AspNetCore.SignalR;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Pufzi.Api.Hubs;

/// <summary>
/// Identifică utilizatorul autentificat pentru
/// conexiunile SignalR, folosind identificatorul din JWT.
/// </summary>
public sealed class NotificationHubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var userId = connection.User?
            .FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userId, out var parsedUserId) ||
            parsedUserId == Guid.Empty)
        {
            return null;
        }

        return parsedUserId.ToString("D");
    }
}