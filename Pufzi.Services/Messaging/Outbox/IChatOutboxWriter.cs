namespace Pufzi.Services.Messaging.Outbox;

public interface IChatOutboxWriter
{
    Guid Enqueue(ChatOutboxWriteRequest request);
}