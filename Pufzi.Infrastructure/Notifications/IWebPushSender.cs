namespace Pufzi.Infrastructure.Notifications;

public interface IWebPushSender
{
    Task<WebPushSendResult> SendAsync(
        WebPushSendRequest request,
        CancellationToken cancellationToken = default);
}