namespace Pufzi.Api.Security;

internal sealed class ChatActorForbiddenException
    : Exception
{
    public ChatActorForbiddenException(string message)
        : base(message)
    {
    }
}