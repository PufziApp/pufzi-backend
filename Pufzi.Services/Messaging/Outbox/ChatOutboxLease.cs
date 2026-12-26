using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxLease
{
    public required ChatOutbox OutboxEvent
    {
        get;
        init;
    }

    public required Guid LockId
    {
        get;
        init;
    }
}