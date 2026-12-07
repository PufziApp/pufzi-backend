using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;

namespace Pufzi.Services.Messaging;

public interface IWebPushSubscriptionService
{
    WebPushConfigurationResponse GetConfiguration();

    Task<WebPushSubscriptionResponse> RegisterSubscriptionAsync(
        Guid userId,
        Guid sessionId,
        RegisterWebPushSubscriptionRequest request,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task<WebPushSubscriptionListResponse> GetSubscriptionsAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<UnregisterWebPushSubscriptionResponse> UnregisterSubscriptionAsync(
        Guid userId,
        Guid sessionId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default);
}