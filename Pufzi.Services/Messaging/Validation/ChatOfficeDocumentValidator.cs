using System.IO.Compression;
using System.Xml;

namespace Pufzi.Services.Messaging.Validation;

internal static class ChatOfficeDocumentValidator
{
    private const int MaxEntries = 2048;

    private const long MaxUncompressedSize =
        100L * 1024 * 1024;

    private const long MaxEntrySize =
        50L * 1024 * 1024;

    private const long MaxCompressionRatio = 200;

    private const string ContentTypesNamespace =
        "http://schemas.openxmlformats.org/package/2006/content-types";

    private const string RelationshipsNamespace =
        "http://schemas.openxmlformats.org/package/2006/relationships";

    public static async Task<bool> IsValidAsync(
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

        var extension = Path.GetExtension(fileName)
            .ToLowerInvariant();

        if (extension is not (".docx" or ".xlsx"))
        {
            return false;
        }

        if (content.Length <= 0 ||
            content.Length >
                ChatAttachmentPolicy.MaxDocumentSizeBytes)
        {
            return false;
        }

        var originalPosition = content.Position;

        try
        {
            content.Position = 0;

            using var archive = new ZipArchive(
                content,
                ZipArchiveMode.Read,
                leaveOpen: true);

            if (archive.Entries.Count == 0 ||
                archive.Entries.Count > MaxEntries)
            {
                return false;
            }

            var entryNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var buffer = new byte[81920];

            long totalUncompressedSize = 0;

            foreach (var entry in archive.Entries)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                if (!IsValidEntryName(entry.FullName) ||
                    !entryNames.Add(entry.FullName) ||
                    IsForbiddenEntry(entry.FullName))
                {
                    return false;
                }

                if (entry.Length < 0 ||
                    entry.Length > MaxEntrySize)
                {
                    return false;
                }

                if (entry.Length > 0 &&
                    entry.CompressedLength <= 0)
                {
                    return false;
                }

                if (entry.CompressedLength > 0 &&
                    (double)entry.Length /
                        entry.CompressedLength >
                            MaxCompressionRatio)
                {
                    return false;
                }

                await using var entryStream = entry.Open();

                long actualEntrySize = 0;

                while (true)
                {
                    var bytesRead =
                        await entryStream.ReadAsync(
                            buffer.AsMemory(),
                            cancellationToken);

                    if (bytesRead == 0)
                    {
                        break;
                    }

                    actualEntrySize += bytesRead;
                    totalUncompressedSize += bytesRead;

                    if (actualEntrySize > MaxEntrySize ||
                        actualEntrySize > entry.Length ||
                        totalUncompressedSize >
                            MaxUncompressedSize)
                    {
                        return false;
                    }
                }

                if (actualEntrySize != entry.Length)
                {
                    return false;
                }
            }

            var contentTypes = archive.GetEntry(
                "[Content_Types].xml");

            var rootRelationships = archive.GetEntry(
                "_rels/.rels");

            if (contentTypes is null ||
                rootRelationships is null)
            {
                return false;
            }

            var mainPart = extension == ".docx"
                ? "word/document.xml"
                : "xl/workbook.xml";

            if (archive.GetEntry(mainPart) is null)
            {
                return false;
            }

            if (!await ValidateContentTypesAsync(
                    contentTypes,
                    extension,
                    mainPart,
                    cancellationToken))
            {
                return false;
            }

            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.EndsWith(
                        ".rels",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!await ValidateRelationshipsAsync(
                        entry,
                        cancellationToken))
                {
                    return false;
                }
            }

            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (XmlException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
        finally
        {
            content.Position = originalPosition;
        }
    }

    private static bool IsValidEntryName(
        string name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.Length > 1024 ||
            name.StartsWith('/') ||
            name.Contains('\\') ||
            name.Contains(':') ||
            name.Contains('%') ||
            name.Any(char.IsControl))
        {
            return false;
        }

        var segments = name
            .TrimEnd('/')
            .Split('/');

        return segments.All(segment =>
            !string.IsNullOrWhiteSpace(segment) &&
            segment != "." &&
            segment != "..");
    }

    private static bool IsForbiddenEntry(
        string name)
    {
        var normalized = name.ToLowerInvariant();

        return normalized.Contains("vbaproject") ||
               normalized.Contains("vbadata") ||
               normalized.Contains("/activex/") ||
               normalized.Contains("/embeddings/") ||
               normalized.Contains("/externallinks/") ||
               normalized.Contains("/macrosheets/") ||
               normalized.Contains("/dialogsheets/") ||
               normalized.EndsWith(".bin") ||
               normalized.EndsWith(".exe") ||
               normalized.EndsWith(".dll") ||
               normalized.EndsWith(".js") ||
               normalized.EndsWith(".vbs") ||
               normalized.EndsWith(".ps1") ||
               normalized.EndsWith(".bat") ||
               normalized.EndsWith(".cmd") ||
               normalized.EndsWith(".html") ||
               normalized.EndsWith(".htm") ||
               normalized.EndsWith(".svg");
    }

    private static async Task<bool>
        ValidateContentTypesAsync(
            ZipArchiveEntry entry,
            string extension,
            string mainPart,
            CancellationToken cancellationToken)
    {
        var expectedContentType =
            extension == ".docx"
                ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"
                : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";

        await using var stream = entry.Open();

        using var reader = XmlReader.Create(
            stream,
            CreateXmlSettings());

        var hasExpectedMainPart = false;
        var hasValidRoot = false;

        while (await reader.ReadAsync())
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Depth == 0)
            {
                if (reader.LocalName != "Types" ||
                    reader.NamespaceURI !=
                        ContentTypesNamespace)
                {
                    return false;
                }

                hasValidRoot = true;
            }

            var contentType =
                reader.GetAttribute("ContentType");

            if (contentType is not null &&
                IsForbiddenContentType(contentType))
            {
                return false;
            }

            if (reader.LocalName == "Override" &&
                reader.NamespaceURI ==
                    ContentTypesNamespace &&
                string.Equals(
                    reader.GetAttribute("PartName"),
                    "/" + mainPart,
                    StringComparison.Ordinal))
            {
                if (!string.Equals(
                        contentType,
                        expectedContentType,
                        StringComparison.Ordinal) ||
                    hasExpectedMainPart)
                {
                    return false;
                }

                hasExpectedMainPart = true;
            }
        }

        return hasValidRoot && hasExpectedMainPart;
    }

    private static bool IsForbiddenContentType(
        string contentType)
    {
        var normalized =
            contentType.ToLowerInvariant();

        return normalized.Contains("macroenabled") ||
               normalized.Contains("vbaproject") ||
               normalized.Contains("activex") ||
               normalized.Contains("oleobject") ||
               normalized.Contains("macrosheet") ||
               normalized.Contains("externallink");
    }

    private static async Task<bool>
        ValidateRelationshipsAsync(
            ZipArchiveEntry entry,
            CancellationToken cancellationToken)
    {
        await using var stream = entry.Open();

        using var reader = XmlReader.Create(
            stream,
            CreateXmlSettings());

        var hasValidRoot = false;

        while (await reader.ReadAsync())
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Depth == 0)
            {
                if (reader.LocalName != "Relationships" ||
                    reader.NamespaceURI !=
                        RelationshipsNamespace)
                {
                    return false;
                }

                hasValidRoot = true;
            }

            if (reader.LocalName != "Relationship")
            {
                continue;
            }

            if (reader.NamespaceURI !=
                RelationshipsNamespace)
            {
                return false;
            }

            var targetMode =
                reader.GetAttribute("TargetMode");

            var target =
                reader.GetAttribute("Target");

            var relationshipType =
                reader.GetAttribute("Type");

            if (targetMode is not null &&
                !string.Equals(
                    targetMode,
                    "Internal",
                    StringComparison.Ordinal))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(target) ||
                string.IsNullOrWhiteSpace(
                    relationshipType))
            {
                return false;
            }

            if (target.Contains(':') ||
                target.Contains('\\') ||
                target.Contains('%') ||
                target.StartsWith("//") ||
                target.Any(char.IsControl))
            {
                return false;
            }

            var normalizedType =
                relationshipType.ToLowerInvariant();

            if (normalizedType.Contains("oleobject") ||
                normalizedType.Contains("activex") ||
                normalizedType.Contains("vbaproject") ||
                normalizedType.Contains("externallink") ||
                normalizedType.EndsWith("/package") ||
                normalizedType.EndsWith("/attachedtemplate"))
            {
                return false;
            }
        }

        return hasValidRoot;
    }

    private static XmlReaderSettings CreateXmlSettings()
    {
        return new XmlReaderSettings
        {
            Async = true,

            DtdProcessing = DtdProcessing.Prohibit,

            XmlResolver = null,

            MaxCharactersInDocument =
                5L * 1024 * 1024,

            MaxCharactersFromEntities = 1024,

            IgnoreComments = true,

            IgnoreProcessingInstructions = true,

            CloseInput = false
        };
    }
}