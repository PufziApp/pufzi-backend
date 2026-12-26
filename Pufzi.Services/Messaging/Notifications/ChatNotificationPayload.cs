using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace Pufzi.Services.Messaging.Notifications;

public sealed record ChatNotificationPayload(
    Guid ConversationId,
    Guid ChatMessageId,
    DateTime MessageCreatedAtUtc)
{
    public static readonly TimeSpan MaximumAge =
        TimeSpan.FromMinutes(30);

    public DateTime ExpiresAtUtc =>
        MessageCreatedAtUtc.Add(MaximumAge);

    public string IdempotencyKey =>
        $"chat:message:{ChatMessageId:D}";

    public Dictionary<string, string> ToData()
    {
        return new Dictionary<string, string>
        {
            ["conversationId"] =
                ConversationId.ToString("D"),

            ["chatMessageId"] =
                ChatMessageId.ToString("D"),

            ["messageCreatedAtUtc"] =
                MessageCreatedAtUtc.ToString(
                    "O",
                    CultureInfo.InvariantCulture)
        };
    }

    public static bool TryRead(
        string? dataJson,
        [NotNullWhen(true)]
        out ChatNotificationPayload? payload)
    {
        payload = null;

        if (string.IsNullOrWhiteSpace(dataJson))
        {
            return false;
        }

        try
        {
            var data =
                JsonSerializer.Deserialize<
                    Dictionary<string, string>>(
                        dataJson);

            if (data is null)
            {
                return false;
            }

            if (!data.TryGetValue(
                    "conversationId",
                    out var conversationValue) ||
                !Guid.TryParse(
                    conversationValue,
                    out var conversationId) ||
                conversationId == Guid.Empty)
            {
                return false;
            }

            if (!data.TryGetValue(
                    "chatMessageId",
                    out var messageValue) ||
                !Guid.TryParse(
                    messageValue,
                    out var messageId) ||
                messageId == Guid.Empty)
            {
                return false;
            }

            if (!data.TryGetValue(
                    "messageCreatedAtUtc",
                    out var createdAtValue) ||
                !DateTime.TryParseExact(
                    createdAtValue,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var createdAtUtc) ||
                createdAtUtc.Kind != DateTimeKind.Utc ||
                createdAtUtc >
                    DateTime.MaxValue.Subtract(MaximumAge))
            {
                return false;
            }

            payload = new ChatNotificationPayload(
                conversationId,
                messageId,
                createdAtUtc);

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}