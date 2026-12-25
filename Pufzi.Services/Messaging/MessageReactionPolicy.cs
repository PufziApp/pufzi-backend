namespace Pufzi.Services.Messaging;

internal static class MessageReactionPolicy
{
    private static readonly HashSet<string> AllowedEmojis =
        new(StringComparer.Ordinal)
        {
            "❤️", "😂", "😍", "😮",
            "😢", "😡", "😊", "🥰",
            "👍", "👎", "👏", "🙏",
            "🙌", "💯", "🔥", "🎉",
            "🐶", "🐱", "🐾", "🦴",
            "🐕", "🐈", "💖", "✨"
        };

    public static string NormalizeEmoji(string? emoji)
    {
        if (string.IsNullOrWhiteSpace(emoji) ||
            emoji.Length > 64)
        {
            throw new ArgumentException(
                "Reacția este invalidă.",
                nameof(emoji));
        }

        var normalizedEmoji = emoji.Trim();

        if (normalizedEmoji == "\u2764")
        {
            normalizedEmoji = "\u2764\uFE0F";
        }

        if (!AllowedEmojis.Contains(normalizedEmoji))
        {
            throw new ArgumentException(
                "Emoji-ul selectat nu este acceptat.",
                nameof(emoji));
        }

        return normalizedEmoji;
    }
}