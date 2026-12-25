using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Controllers.Messaging;
using Pufzi.Api.Security;
using Pufzi.Contracts.Notifications.Requests;
using Pufzi.Contracts.Notifications.Responses;
using Pufzi.Services.Notifications.WebPush;

namespace Pufzi.Api.Controllers;

/// <summary>
/// Gestionează configurarea și abonamentele Web Push
/// asociate sesiunii autentificate.
/// </summary>
[Route("api/notifications/web-push")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class WebPushController
    : MessagingControllerBase
{
    private readonly IWebPushSubscriptionService
        _webPushSubscriptionService;

    public WebPushController(
        IWebPushSubscriptionService webPushSubscriptionService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _webPushSubscriptionService =
            webPushSubscriptionService;
    }

    /// <summary>
    /// Returnează disponibilitatea notificărilor Web Push
    /// și cheia publică VAPID necesară browserului.
    /// </summary>
    [HttpGet("configuration")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(WebPushConfigurationResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<WebPushConfigurationResponse>>
        GetConfigurationAsync(
            CancellationToken cancellationToken)
    {
        await ResolveSessionActorAsync(
            cancellationToken);

        var response =
            _webPushSubscriptionService.GetConfiguration();

        return Ok(response);
    }

    /// <summary>
    /// Înregistrează sau actualizează un abonament
    /// Web Push pentru sesiunea autentificată.
    /// </summary>
    [HttpPost("subscriptions")]
    [RequestSizeLimit(32 * 1024)]
    [EnableRateLimiting(MessagingRateLimitPolicies.WebPush)]
    [ProducesResponseType(
        typeof(WebPushSubscriptionResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<WebPushSubscriptionResponse>>
        RegisterSubscriptionAsync(
            [FromBody] RegisterWebPushSubscriptionRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveSessionActorAsync(
            cancellationToken);

        var userAgent =
            Request.Headers["User-Agent"].ToString();

        var response =
            await _webPushSubscriptionService.RegisterAsync(
                actor.UserId,
                actor.SessionId,
                request,
                userAgent,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Dezactivează un abonament Web Push propriu,
    /// asociat sesiunii autentificate.
    /// </summary>
    [HttpDelete("subscriptions/{subscriptionId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.WebPush)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult>
        UnregisterSubscriptionAsync(
            [FromRoute] Guid subscriptionId,
            [FromQuery, BindRequired]
            [Range(typeof(long), "1", "9007199254740991")]
            long registrationVersion,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveSessionActorAsync(
            cancellationToken);

        await _webPushSubscriptionService.UnregisterAsync(
            actor.UserId,
            actor.SessionId,
            subscriptionId,
            registrationVersion,
            cancellationToken);

        return NoContent();
    }
}