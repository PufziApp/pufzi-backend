using System.Buffers.Binary;

namespace Pufzi.Services.Messaging.Validation;

internal static class ChatAttachmentSignatureValidator
{
    public static async Task<bool> HasValidSignatureAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanRead || !content.CanSeek)
        {
            throw new ArgumentException(
                "Stream-ul trebuie să permită citirea și repoziționarea.",
                nameof(content));
        }

        var originalPosition = content.Position;

        try
        {
            content.Position = 0;

            var buffer = new byte[4096];

            var bytesRead = await content.ReadAtLeastAsync(
                buffer.AsMemory(),
                buffer.Length,
                false,
                cancellationToken);

            return ValidateSignature(
                buffer.AsSpan(0, bytesRead),
                Path.GetExtension(fileName)
                    .ToLowerInvariant(),
                content.Length);
        }
        finally
        {
            content.Position = originalPosition;
        }
    }

    private static bool ValidateSignature(
        ReadOnlySpan<byte> header,
        string extension,
        long contentLength)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" =>
                header.StartsWith(
                    new byte[] { 0xFF, 0xD8, 0xFF }),

            ".png" =>
                header.StartsWith(
                    new byte[]
                    {
                        0x89, 0x50, 0x4E, 0x47,
                        0x0D, 0x0A, 0x1A, 0x0A
                    }),

            ".webp" =>
                IsWebP(header, contentLength),

            ".heic" =>
                IsHeic(header, contentLength),

            ".pdf" =>
                header.StartsWith("%PDF-"u8),

            ".docx" or ".xlsx" =>
                header.StartsWith(
                    new byte[] { 0x50, 0x4B, 0x03, 0x04 }),

            _ => false
        };
    }

    private static bool IsWebP(
        ReadOnlySpan<byte> header,
        long contentLength)
    {
        if (header.Length < 16 ||
            !header[..4].SequenceEqual("RIFF"u8) ||
            !header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return false;
        }

        var declaredSize =
            BinaryPrimitives.ReadUInt32LittleEndian(
                header.Slice(4, 4));

        if ((long)declaredSize + 8 != contentLength)
        {
            return false;
        }

        var chunkType = header.Slice(12, 4);

        return chunkType.SequenceEqual("VP8 "u8) ||
               chunkType.SequenceEqual("VP8L"u8) ||
               chunkType.SequenceEqual("VP8X"u8);
    }

    private static bool IsHeic(
        ReadOnlySpan<byte> header,
        long contentLength)
    {
        if (header.Length < 16 ||
            !header.Slice(4, 4).SequenceEqual("ftyp"u8))
        {
            return false;
        }

        var boxSize =
            BinaryPrimitives.ReadUInt32BigEndian(
                header[..4]);

        if (boxSize < 16 ||
            boxSize > header.Length ||
            boxSize > contentLength ||
            (boxSize - 16) % 4 != 0)
        {
            return false;
        }

        if (IsHeicBrand(header.Slice(8, 4)))
        {
            return true;
        }

        for (var offset = 16;
             offset + 4 <= boxSize;
             offset += 4)
        {
            if (IsHeicBrand(
                    header.Slice(offset, 4)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHeicBrand(
        ReadOnlySpan<byte> brand)
    {
        return brand.SequenceEqual("heic"u8) ||
               brand.SequenceEqual("heix"u8);
    }
}