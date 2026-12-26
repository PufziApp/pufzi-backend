namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă lista abonamentelor Web Push
/// asociate utilizatorului autentificat.
/// </summary>
public class WebPushSubscriptionListResponse
{
    /// <summary>
    /// Lista abonamentelor Web Push ale utilizatorului.
    /// </summary>
    public IReadOnlyList<WebPushSubscriptionResponse> Items { get; set; } =
        Array.Empty<WebPushSubscriptionResponse>();

    /// <summary>
    /// Numărul total al abonamentelor returnate.
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// Numărul abonamentelor active returnate.
    /// </summary>
    public int ActiveCount { get; set; }
}