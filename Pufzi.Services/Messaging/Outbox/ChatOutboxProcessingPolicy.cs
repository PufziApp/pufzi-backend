namespace Pufzi.Services.Messaging.Outbox;

public static class ChatOutboxProcessingPolicy
{
    public const int BatchSize = 20;

    public const int ClaimCandidateCount = 16;

    public const int MaxAttempts = 5;

    public static readonly TimeSpan PollInterval =
        TimeSpan.FromSeconds(5);

    public static readonly TimeSpan LeaseDuration =
        TimeSpan.FromMinutes(2);

    public static readonly TimeSpan LeaseRenewInterval =
        TimeSpan.FromSeconds(30);

    public static TimeSpan GetRetryDelay(
        int attemptCount)
    {
        if (attemptCount < 1 ||
            attemptCount >= MaxAttempts)
        {
            throw new ArgumentOutOfRangeException(
                nameof(attemptCount));
        }

        return attemptCount switch
        {
            1 => TimeSpan.FromSeconds(5),

            2 => TimeSpan.FromSeconds(15),

            3 => TimeSpan.FromSeconds(30),

            4 => TimeSpan.FromSeconds(60),

            _ => throw new ArgumentOutOfRangeException(
                nameof(attemptCount))
        };
    }
}