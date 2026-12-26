using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Gestionează conversațiile utilizatorului autentificat,
/// atât în context de client, cât și în context de salon.
/// </summary>
[Route("api/messaging/conversations")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class ConversationsController
    : MessagingControllerBase
{
    private readonly IConversationService _conversationService;

    public ConversationsController(
        IConversationService conversationService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _conversationService = conversationService;
    }

    /// <summary>
    /// Returnează conversațiile accesibile
    /// utilizatorului autentificat.
    /// </summary>
    [HttpGet]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ConversationListResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<ConversationListResponse>>
        GetConversationsAsync(
            [FromQuery] GetConversationsRequest request,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService.GetConversationsAsync(
                actor,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează detaliile unei conversații accesibile
    /// utilizatorului autentificat.
    /// </summary>
    [HttpGet("{conversationId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ConversationDetailsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationDetailsResponse>>
        GetConversationAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService.GetConversationAsync(
                actor,
                conversationId,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Deschide sau creează conversația dintre
    /// clientul autentificat și salonul selectat.
    /// </summary>
    [HttpPost("customer")]
    [EnableRateLimiting(
        MessagingRateLimitPolicies.ConversationCreate)]
    [ProducesResponseType(
        typeof(ConversationResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationResponse>>
        OpenCustomerConversationAsync(
            [FromBody] CreateCustomerConversationRequest request,
            CancellationToken cancellationToken)
    {
        if (request.BusinessId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul salonului este invalid.");
        }

        var actor = await ResolveActorAsync(
            null,
            cancellationToken);

        var response =
            await _conversationService
                .GetOrCreateCustomerConversationAsync(
                    actor,
                    request.BusinessId,
                    cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Deschide sau creează conversația unui salon
    /// cu un client, conform permisiunilor angajatului.
    /// </summary>
    [HttpPost("business")]
    [EnableRateLimiting(
        MessagingRateLimitPolicies.ConversationCreate)]
    [ProducesResponseType(
        typeof(ConversationResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationResponse>>
        OpenBusinessConversationAsync(
            [FromQuery, Required] Guid? businessId,
            [FromBody] CreateBusinessConversationRequest request,
            CancellationToken cancellationToken)
    {
        if (request.CustomerUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul clientului este invalid.");
        }

        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService
                .GetOrCreateBusinessConversationAsync(
                    actor,
                    request.CustomerUserId,
                    cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Deschide sau creează channel-ul intern
    /// al salonului selectat.
    /// </summary>
    [HttpPost("team")]
    [EnableRateLimiting(
        MessagingRateLimitPolicies.ConversationCreate)]
    [ProducesResponseType(
        typeof(ConversationResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationResponse>>
        OpenTeamConversationAsync(
            [FromQuery, Required] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService
                .GetOrCreateTeamConversationAsync(
                    actor,
                    cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Activează sau dezactivează notificările
    /// pentru o conversație proprie.
    /// </summary>
    [HttpPut("{conversationId:guid}/mute")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Write)]
    [ProducesResponseType(
        typeof(ConversationResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationResponse>>
        SetMutedAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromBody] UpdateConversationMuteRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService.SetMutedAsync(
                actor,
                conversationId,
                request.IsMuted,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Arhivează sau reactivează o conversație
    /// pentru utilizatorul autentificat.
    /// </summary>
    [HttpPut("{conversationId:guid}/archive")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Write)]
    [ProducesResponseType(
        typeof(ConversationResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationResponse>>
        SetArchivedAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromBody] UpdateConversationArchiveRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _conversationService.SetArchivedAsync(
                actor,
                conversationId,
                request.IsArchived,
                cancellationToken);

        return Ok(response);
    }
}