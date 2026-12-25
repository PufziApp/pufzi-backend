using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Gestionează reacțiile asociate mesajelor
/// din conversațiile accesibile.
/// </summary>
[Route(
    "api/messaging/conversations/{conversationId:guid}" +
    "/messages/{messageId:guid}/reactions")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class MessageReactionsController
    : MessagingControllerBase
{
    private readonly IMessageReactionService _messageReactionService;

    public MessageReactionsController(
        IMessageReactionService messageReactionService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _messageReactionService = messageReactionService;
    }

    /// <summary>
    /// Returnează reacțiile unui mesaj,
    /// cu posibilitate de filtrare și paginare.
    /// </summary>
    [HttpGet]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(MessageReactionListResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageReactionListResponse>>
        GetReactionsAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            [FromQuery] GetMessageReactionsRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageReactionService.GetReactionsAsync(
                actor,
                conversationId,
                messageId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Adaugă sau modifică reacția utilizatorului
    /// autentificat la un mesaj.
    /// </summary>
    [HttpPut("me")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Reaction)]
    [ProducesResponseType(
        typeof(MessageReactionUpdateResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageReactionUpdateResponse>>
        SetReactionAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            [FromBody] SetMessageReactionRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageReactionService.SetReactionAsync(
                actor,
                conversationId,
                messageId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Elimină reacția utilizatorului autentificat
    /// de la un mesaj.
    /// </summary>
    [HttpDelete("me")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Reaction)]
    [ProducesResponseType(
        typeof(MessageReactionUpdateResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageReactionUpdateResponse>>
        RemoveReactionAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageReactionService.RemoveReactionAsync(
                actor,
                conversationId,
                messageId,
                cancellationToken);

        return Ok(response);
    }
}