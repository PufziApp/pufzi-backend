namespace Pufzi.Api.Hubs.Messaging;

internal static class ChatHubGroups
{
    public static string User(Guid userId)
    {
        ValidateId(
            userId,
            nameof(userId));

        return $"chat:user:{userId:N}";
    }

    public static string Session(
        Guid userId,
        Guid sessionId)
    {
        ValidateId(
            userId,
            nameof(userId));

        ValidateId(
            sessionId,
            nameof(sessionId));

        return
            $"chat:session:{userId:N}:{sessionId:N}";
    }

    public static string Customer(Guid userId)
    {
        ValidateId(
            userId,
            nameof(userId));

        return $"chat:actor:customer:{userId:N}";
    }

    public static string BusinessMember(
        Guid businessId,
        Guid businessMembershipId)
    {
        ValidateId(
            businessId,
            nameof(businessId));

        ValidateId(
            businessMembershipId,
            nameof(businessMembershipId));

        return
            $"chat:actor:business:{businessId:N}:" +
            $"{businessMembershipId:N}";
    }

    public static string Actor(
        ChatConnectionIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        if (!identity.BusinessId.HasValue &&
            !identity.BusinessMembershipId.HasValue)
        {
            return Customer(identity.UserId);
        }

        if (!identity.BusinessId.HasValue ||
            !identity.BusinessMembershipId.HasValue)
        {
            throw new InvalidOperationException(
                "Identitatea conexiunii este inconsistentă.");
        }

        return BusinessMember(
            identity.BusinessId.Value,
            identity.BusinessMembershipId.Value);
    }

    public static string Conversation(
        Guid conversationId)
    {
        ValidateId(
            conversationId,
            nameof(conversationId));

        return
            $"chat:conversation:{conversationId:N}";
    }

    public static string Participant(
        Guid conversationId,
        Guid participantId)
    {
        ValidateId(
            conversationId,
            nameof(conversationId));

        ValidateId(
            participantId,
            nameof(participantId));

        return
            $"chat:participant:{conversationId:N}:" +
            $"{participantId:N}";
    }

    private static void ValidateId(
        Guid value,
        string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul este invalid.",
                parameterName);
        }
    }
}