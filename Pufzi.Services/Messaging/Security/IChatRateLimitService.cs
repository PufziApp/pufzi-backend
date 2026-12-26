namespace Pufzi.Services.Messaging.Security;

public interface IChatRateLimitService
{
    ChatRateLimitDecision TryAcquireMessageSend(
        Guid userId,
        Guid conversationId);

    ChatRateLimitDecision TryAcquireHubInvocation(
        Guid userId,
        ChatHubRateLimitOperation operation);
}