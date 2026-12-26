namespace Pufzi.Data.Database.Enums;

public enum ChatEventType
{
    ConversationCreated = 1,

    MessageCreated = 2,

    MessageEdited = 3,

    MessageDeleted = 4,

    MessagesRead = 5,

    MessageReactionAdded = 6,

    MessageReactionRemoved = 7,

    ConversationAccessRevoked = 8
}