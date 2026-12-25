namespace Pufzi.Services.Messaging.Security;

public readonly record struct ChatRateLimitDecision(
    bool IsAllowed,
    TimeSpan RetryAfter);