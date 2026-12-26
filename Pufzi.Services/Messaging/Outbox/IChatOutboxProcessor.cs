namespace Pufzi.Services.Messaging.Outbox;

public interface IChatOutboxProcessor
{
    Task<int> ProcessBatchAsync(
        CancellationToken cancellationToken = default);
}