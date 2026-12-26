using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Pufzi.Services.Auth;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConnectionIdentityResolver
{
    private readonly IAuthSessionValidator
        _authSessionValidator;

    private readonly IChatAccessService
        _chatAccessService;

    public ChatConnectionIdentityResolver(
        IAuthSessionValidator authSessionValidator,
        IChatAccessService chatAccessService)
    {
        _authSessionValidator = authSessionValidator;

        _chatAccessService = chatAccessService;
    }

    public async Task<ChatConnectionIdentity>
        ResolveAsync(
            HubCallerContext context,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var principal = context.User;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            throw new UnauthorizedAccessException(
                "Conexiunea nu este autentificată.");
        }

        var userId = RequireGuidClaim(
            principal,
            "sub");

        var sessionId = RequireGuidClaim(
            principal,
            "sid");

        var businessId =
            ResolveBusinessId(context);

        if (!await _authSessionValidator.IsActiveAsync(
                userId,
                sessionId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Sesiunea nu mai este activă.");
        }

        var actor = new ChatActorContext
        {
            UserId = userId,

            SessionId = sessionId,

            BusinessId = businessId
        };

        Guid? businessMembershipId = null;

        if (businessId.HasValue)
        {
            var membership =
                await _chatAccessService
                    .RequireBusinessMembershipAsync(
                        actor,
                        cancellationToken);

            businessMembershipId = membership.Id;
        }

        return new ChatConnectionIdentity
        {
            ConnectionId = context.ConnectionId,

            UserId = userId,

            SessionId = sessionId,

            BusinessId = businessId,

            BusinessMembershipId =
                businessMembershipId,

            ConnectedAt = DateTime.UtcNow
        };
    }

    private static Guid RequireGuidClaim(
        ClaimsPrincipal principal,
        string claimType)
    {
        var claims = principal
            .FindAll(claimType)
            .ToArray();

        if (claims.Length != 1 ||
            !Guid.TryParse(
                claims[0].Value,
                out var value) ||
            value == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Identitatea conexiunii este invalidă.");
        }

        return value;
    }

    private static Guid? ResolveBusinessId(
        HubCallerContext context)
    {
        var httpContext = context.GetHttpContext()
            ?? throw new InvalidOperationException(
                "Contextul HTTP nu este disponibil.");

        var query = httpContext.Request.Query;

        if (!query.TryGetValue(
                "businessId",
                out var values))
        {
            return null;
        }

        if (values.Count != 1 ||
            !Guid.TryParse(
                values[0],
                out var businessId) ||
            businessId == Guid.Empty)
        {
            throw new ArgumentException(
                "Contextul business este invalid.");
        }

        return businessId;
    }
}