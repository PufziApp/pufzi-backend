namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatTypingChange
{
    public required Guid ConversationId
    {
        get;
        init;
    }

    public required Guid ParticipantId
    {
        get;
        init;
    }

    public required DateTime ParticipantJoinedAt
    {
        get;
        init;
    }

    public required long Revision
    {
        get;
        init;
    }

    public required ChatConnectionIdentity OriginIdentity
    {
        get;
        init;
    }

    public required IReadOnlyList<ChatTypingState>
        ActiveConnections
    {
        get;
        init;
    }

    public bool IsTyping =>
        ActiveConnections.Count > 0;

    public DateTime? ExpiresAt =>
        IsTyping
            ? ActiveConnections.Max(x => x.ExpiresAt)
            : null;
}