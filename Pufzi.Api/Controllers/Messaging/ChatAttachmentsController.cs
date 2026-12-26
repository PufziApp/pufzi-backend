using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using Pufzi.Api.Security;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Services.Messaging;

namespace Pufzi.Api.Controllers.Messaging;

/// <summary>
/// Gestionează crearea, încărcarea, verificarea,
/// descărcarea și ștergerea atașamentelor private.
/// </summary>
[Route(
    "api/messaging/conversations/{conversationId:guid}" +
    "/attachments")]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
public sealed class ChatAttachmentsController
    : MessagingControllerBase
{
    // Limita HTTP maximă pentru un singur document.
    // Trebuie să rămână sincronizată cu ChatAttachmentPolicy.
    private const long MaxUploadSizeBytes =
        20L * 1024 * 1024;

    private readonly IChatAttachmentService
        _chatAttachmentService;

    public ChatAttachmentsController(
        IChatAttachmentService chatAttachmentService,
        ChatHttpActorResolver actorResolver)
        : base(actorResolver)
    {
        _chatAttachmentService =
            chatAttachmentService;
    }

    /// <summary>
    /// Returnează limitele și formatele acceptate
    /// pentru atașamentele din mesagerie.
    /// </summary>
    [HttpGet("/api/messaging/attachments/limits")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ChatAttachmentLimitsResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<ChatAttachmentLimitsResponse>>
        GetLimitsAsync(
            CancellationToken cancellationToken)
    {
        await ResolveSessionActorAsync(
            cancellationToken);

        var response =
            _chatAttachmentService.GetLimits();

        return Ok(response);
    }

    /// <summary>
    /// Creează un atașament pending și returnează
    /// informațiile necesare pentru încărcare.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(MessagingRateLimitPolicies.Attachment)]
    [ProducesResponseType(
        typeof(CreateChatAttachmentResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CreateChatAttachmentResponse>>
        CreateAttachmentAsync(
            [FromRoute] Guid conversationId,
            [FromQuery] Guid? businessId,
            [FromBody] CreateChatAttachmentRequest request,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatAttachmentService.CreateAttachmentAsync(
                actor,
                conversationId,
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Încarcă fișierul binar asociat unui atașament
    /// creat anterior.
    /// </summary>
    [HttpPut("{attachmentId:guid}/upload")]
    [Consumes("application/octet-stream")]
    [RequestSizeLimit(MaxUploadSizeBytes)]
    [EnableRateLimiting(MessagingRateLimitPolicies.Attachment)]
    [ProducesResponseType(
        typeof(ChatAttachmentStatusResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status411LengthRequired)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ChatAttachmentStatusResponse>>
        UploadAttachmentAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid attachmentId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        if (!MediaTypeHeaderValue.TryParse(
                Request.ContentType,
                out var mediaType) ||
            !string.Equals(
                mediaType.MediaType.Value,
                "application/octet-stream",
                StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(
                StatusCodes.Status415UnsupportedMediaType,
                new
                {
                    statusCode =
                        StatusCodes.Status415UnsupportedMediaType,

                    message =
                        "Conținutul trebuie transmis " +
                        "ca application/octet-stream."
                });
        }

        if (Request.ContentLength is not long contentLength)
        {
            return StatusCode(
                StatusCodes.Status411LengthRequired,
                new
                {
                    statusCode =
                        StatusCodes.Status411LengthRequired,

                    message =
                        "Dimensiunea fișierului trebuie specificată."
                });
        }

        if (contentLength <= 0)
        {
            throw new ArgumentException(
                "Fișierul este gol.");
        }

        if (contentLength > MaxUploadSizeBytes)
        {
            return StatusCode(
                StatusCodes.Status413PayloadTooLarge,
                new
                {
                    statusCode =
                        StatusCodes.Status413PayloadTooLarge,

                    message =
                        "Dimensiunea maximă a fișierului " +
                        "a fost depășită."
                });
        }

        var response =
            await _chatAttachmentService.UploadAttachmentAsync(
                actor,
                conversationId,
                attachmentId,
                Request.Body,
                contentLength,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează starea curentă a unui atașament
    /// accesibil utilizatorului autentificat.
    /// </summary>
    [HttpGet("{attachmentId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(
        typeof(ChatAttachmentStatusResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ChatAttachmentStatusResponse>>
        GetAttachmentStatusAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid attachmentId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatAttachmentService
                .GetAttachmentStatusAsync(
                    actor,
                    conversationId,
                    attachmentId,
                    cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Descarcă un atașament privat disponibil,
    /// după verificarea drepturilor de acces.
    /// </summary>
    [HttpGet("{attachmentId:guid}/download")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Read)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult>
        DownloadAttachmentAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid attachmentId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var download =
            await _chatAttachmentService
                .DownloadAttachmentAsync(
                    actor,
                    conversationId,
                    attachmentId,
                    cancellationToken);

        Response.ContentLength =
            download.ContentLength;

        return File(
            download.Content,
            download.ContentType,
            download.FileName,
            enableRangeProcessing: false);
    }

    /// <summary>
    /// Șterge un atașament conform regulilor
    /// de ownership și stării sale curente.
    /// </summary>
    [HttpDelete("{attachmentId:guid}")]
    [EnableRateLimiting(MessagingRateLimitPolicies.Attachment)]
    [ProducesResponseType(
        typeof(DeleteChatAttachmentResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeleteChatAttachmentResponse>>
        DeleteAttachmentAsync(
            [FromRoute] Guid conversationId,
            [FromRoute] Guid attachmentId,
            [FromQuery] Guid? businessId,
            CancellationToken cancellationToken)
    {
        var actor = await ResolveActorAsync(
            businessId,
            cancellationToken);

        var response =
            await _chatAttachmentService.DeleteAttachmentAsync(
                actor,
                conversationId,
                attachmentId,
                cancellationToken);

        return Ok(response);
    }
}