using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Outbox;

public interface IChatRealtimeSender
{
    Task SendAsync(
        ChatOutbox chatEvent,
        CancellationToken cancellationToken = default);
}