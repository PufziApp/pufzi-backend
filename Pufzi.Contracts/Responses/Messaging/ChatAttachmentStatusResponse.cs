namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre starea curentă
/// a unui atașament din cadrul unei conversații.
/// </summary>
public class ChatAttachmentStatusResponse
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
    /// Identificatorul mesajului căruia îi aparține
    /// atașamentul, dacă acesta a fost asociat.
    /// </summary>
    public Guid? MessageId { get; set; }

    /// <summary>
    /// Tipul atașamentului.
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
    /// Tipul MIME al fișierului.
    /// </summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Dimensiunea fișierului exprimată în octeți.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Codul public al motivului respingerii
    /// atașamentului, dacă este cazul.
    /// </summary>
    public string? RejectionCode { get; set; }

    /// <summary>
    /// Indică dacă atașamentul poate fi asociat
    /// unui mesaj nou de către participantul curent.
    /// </summary>
    public bool CanAttach { get; set; }

    /// <summary>
    /// Indică dacă participantul curent poate elimina
    /// atașamentul înainte de trimiterea mesajului.
    /// </summary>
    public bool CanDelete { get; set; }

    /// <summary>
    /// Data și ora UTC la care atașamentul a fost creat.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care atașamentul
    /// a fost actualizat ultima dată.
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care fișierul a fost încărcat,
    /// dacă încărcarea a fost finalizată.
    /// </summary>
    public DateTime? UploadedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care fișierul a fost validat,
    /// dacă validarea a fost finalizată.
    /// </summary>
    public DateTime? ValidatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care atașamentul expiră,
    /// dacă acesta nu a fost asociat unui mesaj.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }
}