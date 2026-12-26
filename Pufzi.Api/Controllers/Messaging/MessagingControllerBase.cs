using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pufzi.Api.Security;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

[ApiController]
[Authorize]
public abstract class MessagingControllerBase
    : ControllerBase
{
    private readonly ChatHttpActorResolver
        _actorResolver;

    protected MessagingControllerBase(
        ChatHttpActorResolver actorResolver)
    {
        _actorResolver = actorResolver;
    }

    protected Task<ChatActorContext> ResolveActorAsync(
        Guid? businessId,
        CancellationToken cancellationToken = default)
    {
        return _actorResolver.ResolveAsync(
            HttpContext,
            businessId,
            cancellationToken);
    }

    protected Task<ChatActorContext> ResolveSessionActorAsync(
        CancellationToken cancellationToken = default)
    {
        return _actorResolver.ResolveSessionActorAsync(
            HttpContext,
            cancellationToken);
    }
}