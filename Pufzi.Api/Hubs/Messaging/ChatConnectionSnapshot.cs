namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatConnectionSnapshot
{
    public required ChatConnectionIdentity Identity
    {
        get;
        init;
    }

    public required IReadOnlyList<ChatConversationSubscription>
        Subscriptions
    {
        get;
        init;
    }
}