namespace Pufzi.Services.Messaging;

public sealed class ChatActorContext
{
    public required Guid UserId { get; init; }

    public required Guid SessionId { get; init; }

    public Guid? BusinessId { get; init; }
}