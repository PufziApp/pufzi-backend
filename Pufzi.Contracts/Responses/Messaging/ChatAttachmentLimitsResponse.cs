namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă limitele și tipurile de fișiere
/// acceptate pentru atașamentele conversațiilor.
/// </summary>
public class ChatAttachmentLimitsResponse
{
    /// <summary>
    /// Numărul maxim de atașamente
    /// care pot fi asociate unui mesaj.
    /// </summary>
    public int MaxAttachmentsPerMessage { get; set; }

    /// <summary>
    /// Dimensiunea maximă a unui fișier de tip imagine,
    /// exprimată în octeți.
    /// </summary>
    public long MaxImageSizeBytes { get; set; }

    /// <summary>
    /// Dimensiunea maximă a unui fișier de tip document,
    /// exprimată în octeți.
    /// </summary>
    public long MaxDocumentSizeBytes { get; set; }

    /// <summary>
    /// Dimensiunea maximă cumulată a atașamentelor
    /// unui mesaj, exprimată în octeți.
    /// </summary>
    public long MaxTotalAttachmentSizeBytes { get; set; }

    /// <summary>
    /// Numărul maxim de atașamente neexpirate și neasociate
    /// unui mesaj pentru aceeași identitate de chat,
    /// indiferent de conversație.
    /// </summary>
    public int MaxPendingAttachmentsPerActor { get; set; }

    /// <summary>
    /// Perioada de valabilitate a unui atașament
    /// neasociat unui mesaj, exprimată în minute.
    /// </summary>
    public int PendingAttachmentExpirationMinutes { get; set; }

    /// <summary>
    /// Lista extensiilor acceptate
    /// pentru fișierele de tip imagine.
    /// </summary>
    public IReadOnlyList<string> AllowedImageExtensions { get; set; } =
        Array.Empty<string>();

    /// <summary>
    /// Lista extensiilor acceptate
    /// pentru fișierele de tip document.
    /// </summary>
    public IReadOnlyList<string> AllowedDocumentExtensions { get; set; } =
        Array.Empty<string>();

    /// <summary>
    /// Lista tipurilor MIME acceptate
    /// pentru fișierele de tip imagine.
    /// </summary>
    public IReadOnlyList<string> AllowedImageContentTypes { get; set; } =
        Array.Empty<string>();

    /// <summary>
    /// Lista tipurilor MIME acceptate
    /// pentru fișierele de tip document.
    /// </summary>
    public IReadOnlyList<string> AllowedDocumentContentTypes { get; set; } =
        Array.Empty<string>();
}