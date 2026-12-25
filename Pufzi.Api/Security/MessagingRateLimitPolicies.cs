using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Pufzi.Api.Security;

public static class MessagingRateLimitPolicies
{
    public const string Read = "chat-read";

    public const string Send = "chat-send";

    public const string Write = "chat-write";

    public const string Reaction = "chat-reaction";

    public const string ConversationCreate =
        "chat-conversation-create";

    public const string Attachment =
        "chat-attachment";

    public const string WebPush =
        "chat-webpush";

    public const string HubConnect =
        "chat-hub-connect";

    public static void Register(
        RateLimiterOptions options)
    {
        AddSlidingWindowPolicy(options, Read, 120);

        AddSlidingWindowPolicy(options, Send, 60);

        AddSlidingWindowPolicy(options, Write, 30);

        AddSlidingWindowPolicy(options, Reaction, 60);

        AddSlidingWindowPolicy(
            options,
            ConversationCreate,
            10);

        AddSlidingWindowPolicy(options, Attachment, 10);

        AddSlidingWindowPolicy(options, WebPush, 10);

        AddSlidingWindowPolicy(options, HubConnect, 60);

        options.OnRejected =
            async (context, cancellationToken) =>
            {
                var response =
                    context.HttpContext.Response;

                if (response.HasStarted)
                {
                    return;
                }

                response.StatusCode =
                    StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(
                        MetadataName.RetryAfter,
                        out var retryAfter))
                {
                    response.Headers["Retry-After"] =
                        Math.Max(
                                1,
                                Math.Ceiling(
                                    retryAfter.TotalSeconds))
                            .ToString(
                                CultureInfo.InvariantCulture);
                }

                await response.WriteAsJsonAsync(
                    new
                    {
                        statusCode =
                            StatusCodes.Status429TooManyRequests,

                        message =
                            "Prea multe cereri. " +
                            "Încearcă din nou mai târziu."
                    },
                    cancellationToken:
                        cancellationToken);
            };
    }

    private static void AddSlidingWindowPolicy(
        RateLimiterOptions options,
        string policyName,
        int permitLimit)
    {
        options.AddPolicy(
            policyName,
            httpContext =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    GetPartitionKey(httpContext),
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,

                        Window = TimeSpan.FromMinutes(1),

                        SegmentsPerWindow = 6,

                        QueueLimit = 0,

                        AutoReplenishment = true
                    }));
    }

    private static string GetPartitionKey(
        HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            Guid.TryParse(
                context.User.FindFirst("sub")?.Value,
                out var userId) &&
            userId != Guid.Empty)
        {
            return $"user:{userId:D}";
        }

        var ipAddress =
            context.Connection.RemoteIpAddress;

        if (ipAddress?.IsIPv4MappedToIPv6 == true)
        {
            ipAddress = ipAddress.MapToIPv4();
        }

        return $"ip:{ipAddress?.ToString() ?? "unknown"}";
    }
}