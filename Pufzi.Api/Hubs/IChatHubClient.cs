using Pufzi.Contracts.Messaging.Responses.Realtime;

namespace Pufzi.Api.Hubs;

public interface IChatHubClient
{
    Task MessageReceived(
        ChatMessageEventResponse response);

    Task MessageEdited(
        ChatMessageEventResponse response);

    Task MessageDeleted(
        ChatMessageEventResponse response);

    Task MessagesRead(
        ChatConversationEventResponse response);

    Task MessageReactionChanged(
        ChatMessageEventResponse response);

    Task ConversationUpdated(
        ChatConversationEventResponse response);

    Task UnreadMessageCountChanged();

    Task ConversationAccessRevoked(
        ChatAccessRevokedEventResponse response);

    Task TypingStarted(
        ChatTypingEventResponse response);

    Task TypingStopped(
        ChatTypingEventResponse response);
}