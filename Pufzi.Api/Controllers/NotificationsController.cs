
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pufzi.Contracts.Notifications.Requests;
using Pufzi.Contracts.Notifications.Responses;
using Pufzi.Services.Notifications;

namespace Pufzi.Api.Controllers;

/// <summary>
/// Gestionează notificările, preferințele și dispozitivele
/// utilizatorului autentificat.
/// </summary>
[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(
        INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    /// <summary>
    /// Returnează notificările utilizatorului autentificat,
    /// paginate și traduse în limba solicitată.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(
        typeof(NotificationListResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationListResponse>>
        GetMyNotificationsAsync(
            [FromQuery, Range(1, 1000000)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20,
            [FromQuery, RegularExpression("^(ro|en|hu)$")]
            string? language = null,
            CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();

        if (language is null)
        {
            var preferences =
                await _notificationService.GetPreferencesAsync(
                    userId,
                    cancellationToken);

            language = preferences.PreferredLanguage;
        }

        var response =
            await _notificationService.GetMyNotificationsAsync(
                userId,
                page,
                pageSize,
                language,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Returnează numărul notificărilor necitite
    /// ale utilizatorului autentificat.
    /// </summary>
    [HttpGet("unread-count")]
    [ProducesResponseType(
        typeof(UnreadNotificationCountResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<UnreadNotificationCountResponse>>
        GetUnreadCountAsync(
            CancellationToken cancellationToken)
    {
        var response =
            await _notificationService.GetUnreadCountAsync(
                GetCurrentUserId(),
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Marchează o notificare proprie ca fiind citită.
    /// </summary>
    [HttpPut("{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsReadAsync(
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        await _notificationService.MarkAsReadAsync(
            GetCurrentUserId(),
            notificationId,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Marchează toate notificările utilizatorului
    /// autentificat ca fiind citite.
    /// </summary>
    [HttpPut("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllAsReadAsync(
        CancellationToken cancellationToken)
    {
        await _notificationService.MarkAllAsReadAsync(
            GetCurrentUserId(),
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Șterge o notificare a utilizatorului autentificat.
    /// </summary>
    [HttpDelete("{notificationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteNotificationAsync(
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        await _notificationService.DeleteNotificationAsync(
            GetCurrentUserId(),
            notificationId,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Returnează preferințele de notificare
    /// ale utilizatorului autentificat.
    /// </summary>
    [HttpGet("preferences")]
    [ProducesResponseType(
        typeof(NotificationPreferencesResponse),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationPreferencesResponse>>
        GetPreferencesAsync(
            CancellationToken cancellationToken)
    {
        var response =
            await _notificationService.GetPreferencesAsync(
                GetCurrentUserId(),
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Actualizează preferințele de notificare,
    /// inclusiv limba preferată și categoriile push.
    /// </summary>
    [HttpPut("preferences")]
    [ProducesResponseType(
        typeof(NotificationPreferencesResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NotificationPreferencesResponse>>
        UpdatePreferencesAsync(
            [FromBody] UpdateNotificationPreferencesRequest request,
            CancellationToken cancellationToken)
    {
        var response =
            await _notificationService.UpdatePreferencesAsync(
                GetCurrentUserId(),
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Înregistrează sau actualizează un dispozitiv
    /// iOS sau Android pentru notificări push,
    /// asociindu-l sesiunii autentificate.
    /// </summary>
    [HttpPost("devices")]
    [ProducesResponseType(
        typeof(UserDeviceResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserDeviceResponse>>
        RegisterDeviceAsync(
            [FromBody] RegisterDeviceRequest request,
            CancellationToken cancellationToken)
    {
        var response =
            await _notificationService.RegisterDeviceAsync(
                GetCurrentUserId(),
                GetCurrentSessionId(),
                request,
                cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Dezactivează un dispozitiv propriu,
    /// oprind viitoarele notificări push către acesta.
    /// </summary>
    [HttpDelete("devices/{deviceId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnregisterDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken)
    {
        await _notificationService.UnregisterDeviceAsync(
            GetCurrentUserId(),
            deviceId,
            cancellationToken);

        return NoContent();
    }

    private Guid GetCurrentUserId()
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userId, out var parsedUserId) ||
            parsedUserId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Utilizatorul nu este autentificat.");
        }

        return parsedUserId;
    }

    private Guid GetCurrentSessionId()
    {
        var sessionId = User.FindFirstValue("sid");

        if (!Guid.TryParse(
                sessionId,
                out var parsedSessionId) ||
            parsedSessionId == Guid.Empty)
        {
            throw new UnauthorizedAccessException(
                "Sesiunea de autentificare este invalidă.");
        }

        return parsedSessionId;
    }
}
