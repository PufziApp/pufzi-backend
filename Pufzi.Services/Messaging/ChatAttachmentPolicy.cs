using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging;

internal static class ChatAttachmentPolicy
{
    public const long MaxImageSizeBytes =
        10L * 1024 * 1024;

    public const long MaxDocumentSizeBytes =
        20L * 1024 * 1024;

    public const long MaxTotalMessageSizeBytes =
        50L * 1024 * 1024;

    public const int MaxAttachmentsPerMessage = 5;

    public const int MaxPendingAttachments = 10;

    public const int MaxFileNameLength = 255;

    public static readonly TimeSpan UploadLifetime =
        TimeSpan.FromMinutes(60);

    private static readonly Dictionary<
        string,
        (ChatAttachmentType Type, string ContentType)>
        AllowedFormats = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = (
                ChatAttachmentType.Image,
                "image/jpeg"),

            [".jpeg"] = (
                ChatAttachmentType.Image,
                "image/jpeg"),

            [".png"] = (
                ChatAttachmentType.Image,
                "image/png"),

            [".webp"] = (
                ChatAttachmentType.Image,
                "image/webp"),

            [".heic"] = (
                ChatAttachmentType.Image,
                "image/heic"),

            [".pdf"] = (
                ChatAttachmentType.Document,
                "application/pdf"),

            [".docx"] = (
                ChatAttachmentType.Document,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),

            [".xlsx"] = (
                ChatAttachmentType.Document,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        };

    public static string NormalizeFileName(
        string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Length > MaxFileNameLength)
        {
            throw new ArgumentException(
                "Numele fișierului este invalid.",
                nameof(fileName));
        }

        var normalized = fileName.Trim();

        if (normalized is "." or ".." ||
            normalized.EndsWith('.') ||
            normalized.Any(c =>
                char.IsControl(c) ||
                char.GetUnicodeCategory(c) ==
                    System.Globalization.UnicodeCategory.Format ||
                "/\\:*?\"<>|".Contains(c)))
        {
            throw new ArgumentException(
                "Numele fișierului conține caractere nepermise.",
                nameof(fileName));
        }

        var extension = Path.GetExtension(normalized);

        if (string.IsNullOrWhiteSpace(
                Path.GetFileNameWithoutExtension(normalized)) ||
            !AllowedFormats.ContainsKey(extension))
        {
            throw new ArgumentException(
                "Extensia fișierului nu este acceptată.",
                nameof(fileName));
        }

        return normalized;
    }

    public static (
        ChatAttachmentType Type,
        string ContentType)
        ValidateMetadata(
            string fileName,
            string? contentType,
            long sizeBytes)
    {
        var normalizedFileName =
            NormalizeFileName(fileName);

        var extension =
            Path.GetExtension(normalizedFileName);

        var format = AllowedFormats[extension];

        if (string.IsNullOrWhiteSpace(contentType) ||
            !string.Equals(
                contentType.Trim(),
                format.ContentType,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Tipul MIME nu corespunde extensiei fișierului.",
                nameof(contentType));
        }

        var maxSize = GetMaxSizeBytes(format.Type);

        if (sizeBytes <= 0 || sizeBytes > maxSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sizeBytes),
                "Dimensiunea fișierului nu este acceptată.");
        }

        return format;
    }

    public static long GetMaxSizeBytes(
        ChatAttachmentType type)
    {
        return type switch
        {
            ChatAttachmentType.Image =>
                MaxImageSizeBytes,

            ChatAttachmentType.Document =>
                MaxDocumentSizeBytes,

            _ => throw new ArgumentOutOfRangeException(
                nameof(type))
        };
    }

    public static IReadOnlyList<string>
        GetAllowedExtensions(ChatAttachmentType type)
    {
        return AllowedFormats
            .Where(x => x.Value.Type == type)
            .Select(x => x.Key)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
    }

    public static IReadOnlyList<string>
        GetAllowedContentTypes(ChatAttachmentType type)
    {
        return AllowedFormats
            .Where(x => x.Value.Type == type)
            .Select(x => x.Value.ContentType)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
    }
}