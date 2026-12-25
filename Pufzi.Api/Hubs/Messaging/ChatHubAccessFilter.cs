using Microsoft.AspNetCore.SignalR;
using Pufzi.Api.Hubs;
using Pufzi.Services.Messaging.Security;

namespace Pufzi.Api.Hubs.Messaging;

internal sealed class ChatHubAccessFilter
    : IHubFilter
{
    private readonly IChatConnectionRegistry
        _connectionRegistry;

    private readonly ChatConnectionAccessValidator
        _accessValidator;

    private readonly IChatRateLimitService
        _chatRateLimitService;

    public ChatHubAccessFilter(
        IChatConnectionRegistry connectionRegistry,
        ChatConnectionAccessValidator accessValidator,
        IChatRateLimitService chatRateLimitService)
    {
        _connectionRegistry = connectionRegistry;
        _accessValidator = accessValidator;
        _chatRateLimitService = chatRateLimitService;
    }

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<
            HubInvocationContext,
            ValueTask<object?>> next)
    {
        var context = invocationContext.Context;

        var connection =
            _connectionRegistry.GetConnection(
                context.ConnectionId);

        if (connection is null)
        {
            AbortConnection(context);

            throw new HubException(
                "Sesiunea sau accesul la mesagerie nu mai este valid.");
        }

        var operation =
            invocationContext.HubMethodName switch
            {
                nameof(ChatHub.JoinConversation) or
                nameof(ChatHub.LeaveConversation) =>
                    ChatHubRateLimitOperation.JoinLeave,

                nameof(ChatHub.StartTyping) or
                nameof(ChatHub.StopTyping) =>
                    ChatHubRateLimitOperation.Typing,

                _ => ChatHubRateLimitOperation.Other
            };

        var rateLimit =
            _chatRateLimitService.TryAcquireHubInvocation(
                connection.Identity.UserId,
                operation);

        if (!rateLimit.IsAllowed)
        {
            var retryAfterSeconds = Math.Max(
                1,
                (int)Math.Ceiling(
                    rateLimit.RetryAfter.TotalSeconds));

            throw new HubException(
                $"RATE_LIMITED:{retryAfterSeconds}");
        }

        if (!await _accessValidator
                .IsConnectionActiveAsync(
                    connection.Identity,
                    context.ConnectionAborted))
        {
            AbortConnection(context);

            throw new HubException(
                "Sesiunea sau accesul la mesagerie nu mai este valid.");
        }

        return await next(invocationContext);
    }

    private void AbortConnection(
        HubCallerContext context)
    {
        if (!_connectionRegistry.TryAbortConnection(
                context.ConnectionId))
        {
            context.Abort();
        }
    }
}