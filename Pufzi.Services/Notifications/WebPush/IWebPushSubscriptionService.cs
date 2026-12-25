using Pufzi.Contracts.Notifications.Requests;
using Pufzi.Contracts.Notifications.Responses;

namespace Pufzi.Services.Notifications.WebPush;

public interface IWebPushSubscriptionService
{
    WebPushConfigurationResponse GetConfiguration();

    Task<WebPushSubscriptionResponse> RegisterAsync(
        Guid userId,
        Guid sessionId,
        RegisterWebPushSubscriptionRequest request,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task UnregisterAsync(
        Guid userId,
        Guid sessionId,
        Guid subscriptionId,
        long registrationVersion,
        CancellationToken cancellationToken = default);
}