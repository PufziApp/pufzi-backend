namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul creării unui atașament
/// care urmează să fie încărcat într-o conversație.
/// </summary>
public class CreateChatAttachmentResponse
{
    /// <summary>
    /// Identificatorul unic al atașamentului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificatorul unic al conversației.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Tipul estimat al atașamentului.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Starea curentă a atașamentului.
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Numele original al fișierului.
    /// </summary>
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>
    /// Tipul MIME declarat al fișierului.
    /// </summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Dimensiunea declarată a fișierului,
    /// exprimată în octeți.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Ruta protejată utilizată pentru
    /// încărcarea conținutului fișierului.
    /// </summary>
    public string UploadUrl { get; set; } = string.Empty;

    /// <summary>
    /// Data și ora UTC la care atașamentul a fost creat.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care atașamentul expiră
    /// dacă nu este asociat unui mesaj.
    /// </summary>
    public DateTime ExpiresAt { get; set; }
}