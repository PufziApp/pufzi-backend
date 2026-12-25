namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatTypingState
{
    public required ChatConnectionIdentity Identity
    {
        get;
        init;
    }

    public required ChatConversationSubscription Subscription
    {
        get;
        init;
    }

    public required DateTime RefreshedAt
    {
        get;
        init;
    }

    public required DateTime ExpiresAt
    {
        get;
        init;
    }
}