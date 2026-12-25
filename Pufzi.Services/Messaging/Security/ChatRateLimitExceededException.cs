namespace Pufzi.Services.Messaging.Security;

public sealed class ChatRateLimitExceededException
    : Exception
{
    public TimeSpan RetryAfter { get; }

    public ChatRateLimitExceededException(
        TimeSpan retryAfter)
        : base(
            "Prea multe cereri. " +
            "Încearcă din nou mai târziu.")
    {
        RetryAfter = retryAfter;
    }
}