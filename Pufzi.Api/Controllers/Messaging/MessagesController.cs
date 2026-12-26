using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Gestionează mesajele din conversațiile
/// accesibile utilizatorului autentificat.
/// </summary>
[Route("api/messaging/conversations/{conversationId:guid}/messages")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class MessagesController
    : MessagingControllerBase
{
    private readonly IMessageService _messageService;

    public MessagesController(
        IMessageService messageService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _messageService = messageService;
    }

    /// <summary>
    /// Returnează mesajele unei conversații,
    /// utilizând paginarea bazată pe secvență.
    /// </summary>
    [HttpGet]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(MessageListResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageListResponse>>
        GetMessagesAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromQuery] GetMessagesRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageService.GetMessagesAsync(
                actor,
                conversationId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează un mesaj individual
    /// dintr-o conversație accesibilă.
    /// </summary>
    [HttpGet("{messageId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(MessageResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageResponse>>
        GetMessageAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageService.GetMessageAsync(
                actor,
                conversationId,
                messageId,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Trimite un mesaj nou, inclusiv reply-uri
    /// și atașamente încărcate anterior.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(MessagingRateLimitPolicies.Send)]
    [ProducesResponseType(
        typeof(MessageResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageResponse>>
        SendMessageAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromBody] SendMessageRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageService.SendMessageAsync(
                actor,
                conversationId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Editează un mesaj propriu, conform regulilor
    /// de editare și versiunii cunoscute de client.
    /// </summary>
    [HttpPut("{messageId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Write)]
    [ProducesResponseType(
        typeof(MessageResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageResponse>>
        EditMessageAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            [FromBody] EditMessageRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageService.EditMessageAsync(
                actor,
                conversationId,
                messageId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Șterge logic un mesaj propriu, conform
    /// regulilor de ștergere și versiunii mesajului.
    /// </summary>
    [HttpDelete("{messageId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Write)]
    [ProducesResponseType(
        typeof(MessageResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageResponse>>
        DeleteMessageAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid messageId,
            [FromQuery] Guid? businessId,
            [FromQuery] DeleteMessageRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _messageService.DeleteMessageAsync(
                actor,
                conversationId,
                messageId,
                request,
                cancellationToken);

        return Ok(response);
    }
}