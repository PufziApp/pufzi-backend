using System.Security.Claims;
using Pufzi.Services.Auth;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Security;

public sealed class ChatHttpActorResolver
{
    private readonly IAuthSessionValidator
        _authSessionValidator;

    private readonly IChatAccessService
        _chatAccessService;

    public ChatHttpActorResolver(
        IAuthSessionValidator authSessionValidator,
        IChatAccessService chatAccessService)
    {
        _authSessionValidator = authSessionValidator;
        _chatAccessService = chatAccessService;
    }

    public async Task<ChatActorContext> ResolveAsync(
        HttpContext context,
        Guid? businessId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        ValidateBusinessContext(
            context,
            businessId);

        var sessionActor =
            await ResolveSessionActorAsync(
                context,
                cancellationToken);

        var actor = new ChatActorContext
        {
            UserId = sessionActor.UserId,

            SessionId = sessionActor.SessionId,

            BusinessId = businessId
        };

        if (actor.BusinessId.HasValue)
        {
            try
            {
                await _chatAccessService
                    .RequireBusinessMembershipAsync(
                        actor,
                        cancellationToken);
            }
            catch (UnauthorizedAccessException)
            {
                await RequireActiveSessionAsync(
                    actor,
                    cancellationToken);

                throw new ChatActorForbiddenException(
                    "Nu ai acces la mesageria acestui salon.");
            }
        }

        return actor;
    }

    public async Task<ChatActorContext>
        ResolveSessionActorAsync(
            HttpContext context,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var principal = context.User;

        if (principal.Identity?.IsAuthenticated != true)
        {
            throw new UnauthorizedAccessException(
                "Utilizatorul nu este autentificat.");
        }

        var userId =
            RequireGuidClaim(
                principal,
                "sub");

        var sessionId =
            RequireGuidClaim(
                principal,
                "sid");

        var actor = new ChatActorContext
        {
            UserId = userId,
            SessionId = sessionId,
            BusinessId = null
        };

        await RequireActiveSessionAsync(
            actor,
            cancellationToken);

        return actor;
    }

    private async Task RequireActiveSessionAsync(
        ChatActorContext actor,
        CancellationToken cancellationToken)
    {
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

    private static Guid RequireGuidClaim(
        ClaimsPrincipal principal,
        string claimType)
    {
        var claims =
            principal.FindAll(claimType).ToArray();

        if (claims.Length != 1 ||
            !Guid.TryParse(
                claims[0].Value,
                out var value) ||
            value == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Identitatea utilizatorului este invalidă.");
        }

        return value;
    }

    private static void ValidateBusinessContext(
        HttpContext context,
        Guid? businessId)
    {
        if (!context.Request.Query.TryGetValue(
                "businessId",
                out var values))
        {
            if (businessId.HasValue)
            {
                throw new ArgumentException(
                    "Contextul business este invalid.");
            }

            return;
        }

        if (values.Count != 1 ||
            !Guid.TryParse(
                values[0],
                out var parsedBusinessId) ||
            parsedBusinessId == Guid.Empty ||
            businessId != parsedBusinessId)
        {
            throw new ArgumentException(
                "Contextul business este invalid.");
        }
    }
}