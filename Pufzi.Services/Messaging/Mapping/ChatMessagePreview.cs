using System.Globalization;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Mapping;

internal static class ChatMessagePreview
{
    private const int MaxPreviewLength = 120;

    public static string? Create(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.DeletedAt.HasValue ||
            string.IsNullOrWhiteSpace(message.Content))
        {
            return null;
        }

        var content = message.Content.Trim();

        var textElements =
            StringInfo.ParseCombiningCharacters(content);

        if (textElements.Length <= MaxPreviewLength)
        {
            return content;
        }

        var endIndex =
            textElements[MaxPreviewLength - 1];

        return content[..endIndex] + "…";
    }
}