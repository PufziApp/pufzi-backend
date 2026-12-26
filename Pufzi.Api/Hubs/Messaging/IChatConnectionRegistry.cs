namespace Pufzi.Api.Hubs.Messaging;

internal interface IChatConnectionRegistry
{
    bool TryRegister(
        ChatConnectionIdentity identity,
        Action abortConnection);

    ChatConnectionSnapshot? GetConnection(
        string connectionId);

    ChatConnectionSnapshot? RemoveConnection(
        string connectionId);

    bool TryAbortConnection(
        string connectionId);

    bool TryAbortConnectionForSubscription(
        string connectionId,
        ChatConversationSubscription expectedSubscription);

    bool TrySubscribe(
        string connectionId,
        ChatConversationSubscription subscription);

    ChatConversationSubscription? RemoveSubscription(
        string connectionId,
        Guid conversationId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetConnections();

    IReadOnlyList<ChatConnectionSnapshot>
        GetUserConnections(Guid userId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetSessionConnections(
            Guid userId,
            Guid sessionId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetCustomerConnections(Guid userId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetBusinessMemberConnections(
            Guid businessId,
            Guid businessMembershipId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetConversationConnections(
            Guid conversationId);

    IReadOnlyList<ChatConnectionSnapshot>
        GetParticipantConnections(
            Guid conversationId,
            Guid participantId);
}