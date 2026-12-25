namespace Pufzi.Services.Notifications.WebPush;

public interface IWebPushDeliveryService
{
    Task<int> CreateDeliveriesAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);
}