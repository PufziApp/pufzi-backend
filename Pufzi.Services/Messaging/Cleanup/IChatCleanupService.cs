namespace Pufzi.Services.Messaging.Cleanup;

public interface IChatCleanupService
{
    Task<ChatCleanupResult> CleanupAsync(
        CancellationToken cancellationToken = default);
}