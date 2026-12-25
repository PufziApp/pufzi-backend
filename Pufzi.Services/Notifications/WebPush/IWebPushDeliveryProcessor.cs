namespace Pufzi.Services.Notifications.WebPush;

public interface IWebPushDeliveryProcessor
{
    Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default);
}