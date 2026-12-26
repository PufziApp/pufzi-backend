using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Infrastructure.Configuration;
using WebPush;

namespace Pufzi.Infrastructure.Notifications;

public sealed class WebPushSender
    : IWebPushSender
{
    private const int MaximumPayloadBytes = 3072;

    private static readonly HttpClient Client =
        new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,

            ConnectCallback =
                WebPushNetworkGuard.ConnectAsync,

            PooledConnectionLifetime =
                TimeSpan.FromMinutes(5),

            ConnectTimeout =
                TimeSpan.FromSeconds(10),

            MaxConnectionsPerServer = 16
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

    private static readonly JsonSerializerOptions
        SerializerOptions = new()
        {
            DefaultIgnoreCondition =
                JsonIgnoreCondition.WhenWritingNull
        };

    private readonly WebPushOptions
        _options;

    private readonly TimeProvider
        _timeProvider;

    private readonly ILogger<WebPushSender>
        _logger;

    public WebPushSender(
        IOptions<WebPushOptions> options,
        TimeProvider timeProvider,
        ILogger<WebPushSender> logger)
    {
        _options = options.Value;

        _timeProvider = timeProvider;

        _logger = logger;
    }

    public async Task<WebPushSendResult> SendAsync(
        WebPushSendRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled)
        {
            return new WebPushSendResult
            {
                Status = WebPushSendStatus.Disabled
            };
        }

        if (request.NotificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid notification identifier.");
        }

        if (string.IsNullOrWhiteSpace(_options.Subject) ||
            string.IsNullOrWhiteSpace(_options.PublicKey) ||
            string.IsNullOrWhiteSpace(_options.PrivateKey))
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.PermanentFailure,

                ErrorCode =
                    "WebPushConfigurationInvalid"
            };
        }

        if (!WebPushInputValidator
                .IsAllowedEndpoint(request.Endpoint) ||
            !WebPushInputValidator
                .HasValidSubscriptionKeys(
                    request.P256dh,
                    request.Auth))
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.InvalidSubscription,

                ErrorCode =
                    "InvalidWebPushSubscription"
            };
        }

        if (request.ExpiresAtUtc.Kind != DateTimeKind.Utc)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.PermanentFailure,

                ErrorCode =
                    "InvalidExpirationDate"
            };
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var timeToLive =
            request.ExpiresAtUtc - nowUtc;

        if (timeToLive < TimeSpan.FromSeconds(1))
        {
            return new WebPushSendResult
            {
                Status = WebPushSendStatus.Expired,

                ErrorCode = "NotificationExpired"
            };
        }

        var ttlSeconds =
            (int)Math.Min(
                Math.Floor(timeToLive.TotalSeconds),
                86400);

        var payload =
            JsonSerializer.Serialize(
                new
                {
                    notificationId =
                        request.NotificationId,

                    type =
                        request.Type,

                    title =
                        request.Title,

                    body =
                        request.Message,

                    businessId =
                        request.BusinessId,

                    bookingId =
                        request.BookingId,

                    conversationId =
                        request.ConversationId,

                    chatMessageId =
                        request.ChatMessageId
                },
                SerializerOptions);

        if (Encoding.UTF8.GetByteCount(payload) >
            MaximumPayloadBytes)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.PermanentFailure,

                ErrorCode =
                    "WebPushPayloadTooLarge"
            };
        }

        try
        {
            var subscription =
                new PushSubscription(
                    request.Endpoint,
                    request.P256dh,
                    request.Auth);

            var vapidDetails =
                new VapidDetails(
                    _options.Subject,
                    _options.PublicKey,
                    _options.PrivateKey);

            var sendOptions =
                new Dictionary<string, object>
                {
                    ["vapidDetails"] = vapidDetails,

                    ["TTL"] = ttlSeconds,

                    ["headers"] =
                        new Dictionary<string, object>
                        {
                            ["Urgency"] = "normal",

                            ["Topic"] =
                                request.NotificationId
                                    .ToString("N")
                        }
                };

            using var webPushClient =
                new WebPushClient();

            using var httpRequest =
                webPushClient.GenerateRequestDetails(
                    subscription,
                    payload,
                    sendOptions);

            if (!WebPushInputValidator.IsAllowedEndpoint(
                httpRequest.RequestUri?.AbsoluteUri))
            {
                return new WebPushSendResult
                {
                    Status =
                        WebPushSendStatus.InvalidSubscription,

                    ErrorCode =
                        "InvalidWebPushDestination"
                };
            }

            httpRequest.Version = HttpVersion.Version11;

            httpRequest.VersionPolicy =
                HttpVersionPolicy.RequestVersionExact;

            using var response =
                await Client.SendAsync(
                    httpRequest,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

            var statusCode =
                (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "Web Push notification {NotificationId} " +
                    "was accepted by the provider.",
                    request.NotificationId);

                return new WebPushSendResult
                {
                    Status =
                        WebPushSendStatus.Sent,

                    HttpStatusCode =
                        statusCode
                };
            }

            var status = response.StatusCode switch
            {
                HttpStatusCode.NotFound or
                HttpStatusCode.Gone =>
                    WebPushSendStatus.InvalidSubscription,

                HttpStatusCode.RequestTimeout =>
                    WebPushSendStatus.TemporaryFailure,

                (HttpStatusCode)429 =>
                    WebPushSendStatus.TemporaryFailure,

                _ when statusCode >= 500 =>
                    WebPushSendStatus.TemporaryFailure,

                _ =>
                    WebPushSendStatus.PermanentFailure
            };

            _logger.LogWarning(
                "Web Push notification {NotificationId} " +
                "failed with HTTP status {StatusCode}.",
                request.NotificationId,
                statusCode);

            return new WebPushSendResult
            {
                Status = status,

                HttpStatusCode = statusCode,

                ErrorCode = $"WebPushHttp{statusCode}",

                RetryAfter = GetRetryAfter(response)
            };
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.TemporaryFailure,

                ErrorCode =
                    "WebPushTimeout"
            };
        }
        catch (HttpRequestException)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.TemporaryFailure,

                ErrorCode =
                    "HttpRequestFailed"
            };
        }
        catch (ArgumentException)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.PermanentFailure,

                ErrorCode =
                    "InvalidWebPushRequest"
            };
        }
        catch (CryptographicException)
        {
            return new WebPushSendResult
            {
                Status =
                    WebPushSendStatus.PermanentFailure,

                ErrorCode =
                    "WebPushEncryptionFailed"
            };
        }
    }

    private TimeSpan? GetRetryAfter(
        HttpResponseMessage response)
    {
        var retryAfter =
            response.Headers.RetryAfter;

        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta.HasValue &&
            retryAfter.Delta.Value > TimeSpan.Zero)
        {
            return retryAfter.Delta.Value;
        }

        if (retryAfter.Date.HasValue)
        {
            var delay =
                retryAfter.Date.Value -
                _timeProvider.GetUtcNow();

            return delay > TimeSpan.Zero
                ? delay
                : null;
        }

        return null;
    }
}