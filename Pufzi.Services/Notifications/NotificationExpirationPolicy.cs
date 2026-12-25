using System.Globalization;
using System.Text.Json;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Notifications;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Stabilește perioada de valabilitate
/// a notificărilor push.
/// </summary>
internal static class NotificationExpirationPolicy
{
    internal const int DefaultLifetimeHours = 24;

    public static DateTime GetExpiresAtUtc(
        Notification notification)
    {
        if (notification.Type ==
                NotificationType.ChatMessageReceived)
        {
            return ChatNotificationPayload.TryRead(
                    notification.DataJson,
                    out var payload)
                ? payload.ExpiresAtUtc
                : DateTime.MinValue;
        }

        if (notification.Type is not
            (NotificationType.BookingReminder24Hours or
             NotificationType.BookingReminder2Hours))
        {
            return notification.CreatedAt.AddHours(DefaultLifetimeHours);
        }

        try
        {
            using var document =
                JsonDocument.Parse(notification.DataJson);

            if (document.RootElement.ValueKind !=
                JsonValueKind.Object)
            {
                return DateTime.MinValue;
            }

            if (!document.RootElement.TryGetProperty(
                    "startAtUtc",
                    out var property))
            {
                return DateTime.MinValue;
            }

            if (property.ValueKind != JsonValueKind.String)
            {
                return DateTime.MinValue;
            }

            if (!DateTime.TryParseExact(
                    property.GetString(),
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var startAtUtc))
            {
                return DateTime.MinValue;
            }

            if (startAtUtc.Kind != DateTimeKind.Utc)
            {
                return DateTime.MinValue;
            }

            return notification.Type switch
            {
                NotificationType.BookingReminder24Hours =>
                    startAtUtc
                        .AddHours(-24)
                        .AddMinutes(30),

                NotificationType.BookingReminder2Hours =>
                    startAtUtc
                        .AddHours(-2)
                        .AddMinutes(15),

                _ => DateTime.MinValue
            };
        }
        catch (JsonException)
        {
            return DateTime.MinValue;
        }
    }
}