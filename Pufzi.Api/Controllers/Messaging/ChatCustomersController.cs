using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Permite membrilor unui salon să caute clienții
/// cu care au dreptul să inițieze conversații.
/// </summary>
[Route("api/messaging/customers")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class ChatCustomersController
    : MessagingControllerBase
{
    private readonly IChatCustomerSearchService
        _chatCustomerSearchService;

    public ChatCustomersController(
        IChatCustomerSearchService chatCustomerSearchService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _chatCustomerSearchService =
            chatCustomerSearchService;
    }

    /// <summary>
    /// Caută clienții eligibili pentru conversații,
    /// conform rolului și permisiunilor angajatului.
    /// </summary>
    [HttpGet("search")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ChatCustomerSearchResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<ChatCustomerSearchResponse>>
        SearchCustomersAsync(
            [FromQuery, Required] Guid? businessId,
            [FromQuery] SearchChatCustomersRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatCustomerSearchService
                .SearchCustomersAsync(
                    actor,
                    request,
                    cancellationToken);

        return Ok(response);
    }
}