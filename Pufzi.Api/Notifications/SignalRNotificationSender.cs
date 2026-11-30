using Microsoft.AspNetCore.SignalR;
using Pufzi.Api.Hubs;
using Pufzi.Services.Notifications;

namespace Pufzi.Api.Notifications;

/// <summary>
/// Transmite evenimentele de notificare către
/// utilizatorii conectați prin SignalR.
/// </summary>
public sealed class SignalRNotificationSender
    : INotificationRealtimeSender
{
    private readonly IHubContext<
        NotificationHub,
        INotificationHubClient> _hubContext;

    public SignalRNotificationSender(
        IHubContext<
            NotificationHub,
            INotificationHubClient> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task SendNotificationReceivedAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul notificării este invalid.",
                nameof(notificationId));
        }

        cancellationToken.ThrowIfCancellationRequested();

        await _hubContext.Clients
            .User(userId.ToString("D"))
            .NotificationReceived(notificationId);
    }

    public async Task SendUnreadCountChangedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        cancellationToken.ThrowIfCancellationRequested();

        await _hubContext.Clients
            .User(userId.ToString("D"))
            .UnreadCountChanged();
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul utilizatorului este invalid.",
                nameof(userId));
        }
    }
}