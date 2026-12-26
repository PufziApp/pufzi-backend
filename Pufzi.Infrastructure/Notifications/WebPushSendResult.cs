namespace Pufzi.Infrastructure.Notifications;

public sealed class WebPushSendResult
{
    public required WebPushSendStatus Status { get; init; }

    public int? HttpStatusCode { get; init; }

    public string? ErrorCode { get; init; }

    public TimeSpan? RetryAfter { get; init; }
}