using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pufzi.Infrastructure.Configuration;

namespace Pufzi.Infrastructure.Notifications;

/// <summary>
/// Implementează trimiterea notificărilor push
/// prin Firebase Cloud Messaging.
/// </summary>
public sealed class FirebaseNotificationPushSender
    : INotificationPushSender
{
    private readonly FirebaseOptions _options;

    private readonly FirebaseApp? _firebaseApp;

    private readonly ILogger<FirebaseNotificationPushSender>
        _logger;

    public FirebaseNotificationPushSender(
        IOptions<FirebaseOptions> options,
        ILogger<FirebaseNotificationPushSender> logger,
        FirebaseApp? firebaseApp = null)
    {
        _options = options.Value;
        _logger = logger;
        _firebaseApp = firebaseApp;
    }

    public async Task<NotificationPushResult> SendAsync(
        NotificationPushRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled)
        {
            return new NotificationPushResult
            {
                Status = NotificationPushStatus.Disabled
            };
        }

        if (_firebaseApp is null)
        {
            throw new InvalidOperationException(
                "Firebase Admin SDK is not initialized.");
        }

        if (string.IsNullOrWhiteSpace(request.FcmToken))
        {
            return new NotificationPushResult
            {
                Status = NotificationPushStatus.InvalidToken,

                ErrorCode = "EmptyToken"
            };
        }

        if (request.NotificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Notification identifier is invalid.",
                nameof(request.NotificationId));
        }

        var nowUtc = DateTime.UtcNow;

        if (request.ExpiresAtUtc.Kind != DateTimeKind.Utc)
        {
            return new NotificationPushResult
            {
                Status = NotificationPushStatus.PermanentFailure,

                ErrorCode = "InvalidExpirationDate"
            };
        }

        var timeToLive =
            request.ExpiresAtUtc - nowUtc;

        if (timeToLive < TimeSpan.FromSeconds(1))
        {
            return new NotificationPushResult
            {
                Status = NotificationPushStatus.PermanentFailure,

                ErrorCode = "NotificationExpired"
            };
        }

        var data = new Dictionary<string, string>
        {
            ["notificationId"] =
                request.NotificationId.ToString(),

            ["type"] = request.Type
        };

        if (request.BusinessId.HasValue)
        {
            data["businessId"] =
                request.BusinessId.Value.ToString();
        }

        if (request.BookingId.HasValue)
        {
            data["bookingId"] =
                request.BookingId.Value.ToString();
        }

        if (request.ConversationId.HasValue)
        {
            data["conversationId"] =
                request.ConversationId.Value.ToString();
        }

        if (request.ChatMessageId.HasValue)
        {
            data["chatMessageId"] =
                request.ChatMessageId.Value.ToString();
        }

        var message = new Message
        {
        #pragma warning disable CS0618
            Token = request.FcmToken,
        #pragma warning restore CS0618

            Notification = new Notification
            {
                Title = request.Title,

                Body = request.Message
            },

            Data = data,

            Android = new AndroidConfig
            {
                Priority = Priority.High,

                TimeToLive = timeToLive,

                Notification = new AndroidNotification
                {
                    ChannelId = "pufzi_notifications",

                    Sound = "default",

                    Tag = request.NotificationId.ToString()
                }
            },

            Apns = new ApnsConfig
            {
                Headers = new Dictionary<string, string>
                {
                    ["apns-priority"] = "10",

                    ["apns-push-type"] = "alert",

                    ["apns-expiration"] =
                        new DateTimeOffset(request.ExpiresAtUtc)
                            .ToUnixTimeSeconds()
                            .ToString(
                                System.Globalization
                                    .CultureInfo.InvariantCulture),

                    ["apns-collapse-id"] =
                        request.NotificationId.ToString()
                },

                Aps = new Aps
                {
                    Sound = "default"
                }
            }
        };

        try
        {
            var messaging =
                FirebaseMessaging.GetMessaging(
                    _firebaseApp);

            var messageId =
                await messaging.SendAsync(
                    message,
                    cancellationToken);

            _logger.LogDebug(
                "Push notification {NotificationId} " +
                "was accepted by Firebase.",
                request.NotificationId);

            return new NotificationPushResult
            {
                Status = NotificationPushStatus.Sent,

                ProviderMessageId = messageId
            };
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (FirebaseMessagingException exception)
        {
            var status =
                exception.MessagingErrorCode switch
                {
                    MessagingErrorCode.Unregistered =>
                        NotificationPushStatus.InvalidToken,

                    MessagingErrorCode.Unavailable =>
                        NotificationPushStatus.TemporaryFailure,

                    MessagingErrorCode.Internal =>
                        NotificationPushStatus.TemporaryFailure,

                    MessagingErrorCode.QuotaExceeded =>
                        NotificationPushStatus.TemporaryFailure,

                    MessagingErrorCode.InvalidArgument =>
                        NotificationPushStatus.PermanentFailure,

                    MessagingErrorCode.SenderIdMismatch =>
                        NotificationPushStatus.PermanentFailure,

                    MessagingErrorCode.ThirdPartyAuthError =>
                        NotificationPushStatus.PermanentFailure,

                    _ => NotificationPushStatus.TemporaryFailure
                };

            var errorCode =
                exception.MessagingErrorCode?.ToString()
                ?? exception.ErrorCode.ToString();

            _logger.LogWarning(
                "Push notification {NotificationId} " +
                "failed with status {Status} " +
                "and error code {ErrorCode}.",
                request.NotificationId,
                status,
                errorCode);

            return new NotificationPushResult
            {
                Status = status,

                ErrorCode = errorCode
            };
        }
        catch (HttpRequestException)
        {
            return new NotificationPushResult
            {
                Status = NotificationPushStatus.TemporaryFailure,

                ErrorCode = "HttpRequestFailed"
            };
        }
    }
}