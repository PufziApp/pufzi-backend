namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre un atașament
/// asociat unui mesaj din cadrul unei conversații.
/// </summary>
public class MessageAttachmentResponse
{
    /// <summary>
    /// Identificatorul unic al atașamentului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Tipul atașamentului.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Numele original al fișierului încărcat.
    /// </summary>
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>
    /// Tipul MIME validat al fișierului.
    /// </summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Dimensiunea fișierului exprimată în octeți.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Ruta protejată utilizată pentru accesarea
    /// sau descărcarea atașamentului.
    /// </summary>
    public string DownloadUrl { get; set; } = string.Empty;

    /// <summary>
    /// Data și ora UTC la care fișierul a fost încărcat.
    /// </summary>
    public DateTime UploadedAt { get; set; }
}