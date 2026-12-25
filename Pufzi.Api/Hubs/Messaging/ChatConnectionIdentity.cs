using Pufzi.Services.Messaging;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConnectionIdentity
{
    public required string ConnectionId { get; init; }

    public required Guid UserId { get; init; }

    public required Guid SessionId { get; init; }

    public Guid? BusinessId { get; init; }

    public Guid? BusinessMembershipId { get; init; }

    public required DateTime ConnectedAt { get; init; }

    public ChatActorContext ToActorContext()
    {
        return new ChatActorContext
        {
            UserId = UserId,

            SessionId = SessionId,

            BusinessId = BusinessId
        };
    }
}