using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Gestionează starea de citire, confirmările de citire
/// și numărul mesajelor necitite.
/// </summary>
[Route("api/messaging/conversations")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class ChatReadStateController
    : MessagingControllerBase
{
    private readonly IChatReadStateService _chatReadStateService;

    public ChatReadStateController(
        IChatReadStateService chatReadStateService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _chatReadStateService = chatReadStateService;
    }

    /// <summary>
    /// Returnează starea de citire a participantului
    /// curent într-o conversație.
    /// </summary>
    [HttpGet("{conversationId:guid}/read-state")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ConversationReadStateResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationReadStateResponse>>
        GetReadStateAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatReadStateService.GetReadStateAsync(
                actor,
                conversationId,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează confirmările de citire
    /// ale participanților unei conversații.
    /// </summary>
    [HttpGet("{conversationId:guid}/read-receipts")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ConversationReadReceiptsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationReadReceiptsResponse>>
        GetReadReceiptsAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatReadStateService.GetReadReceiptsAsync(
                actor,
                conversationId,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Marchează mesajele unei conversații
    /// ca fiind citite până la secvența specificată.
    /// </summary>
    [HttpPut("{conversationId:guid}/read-state")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Write)]
    [ProducesResponseType(
        typeof(MarkMessagesAsReadResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MarkMessagesAsReadResponse>>
        MarkMessagesAsReadAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromBody] MarkMessagesAsReadRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatReadStateService.MarkMessagesAsReadAsync(
                actor,
                conversationId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează numărul total al mesajelor necitite
    /// din contextul curent al utilizatorului.
    /// </summary>
    [HttpGet("unread-count")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(UnreadMessageCountResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<UnreadMessageCountResponse>>
        GetUnreadCountAsync(
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatReadStateService.GetUnreadCountAsync(
                actor,
                cancellationToken);

        return Ok(response);
    }
}