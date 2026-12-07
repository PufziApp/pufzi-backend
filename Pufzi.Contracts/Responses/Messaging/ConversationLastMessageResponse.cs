namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile de previzualizare
/// ale ultimului mesaj dintr-o conversație.
/// </summary>
public class ConversationLastMessageResponse
{
    /// <summary>
    /// Identificatorul unic al mesajului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Numărul de secvență al mesajului
    /// în cadrul conversației.
    /// </summary>
    public long Sequence { get; set; }

    /// <summary>
    /// Identificatorul utilizatorului
    /// care a trimis mesajul.
    /// </summary>
    public Guid SenderUserId { get; set; }

    /// <summary>
    /// Tipul participantului care a trimis mesajul.
    /// </summary>
    public string SenderType { get; set; } = string.Empty;

    /// <summary>
    /// Identificatorul apartenenței la business
    /// a expeditorului, dacă este cazul.
    /// </summary>
    public Guid? SenderBusinessMembershipId { get; set; }

    /// <summary>
    /// Numele afișat al expeditorului.
    /// </summary>
    public string SenderDisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Textul de previzualizare al mesajului,
    /// dacă acesta este disponibil.
    /// </summary>
    public string? ContentPreview { get; set; }

    /// <summary>
    /// Indică dacă mesajul a fost trimis
    /// de participantul curent.
    /// </summary>
    public bool IsMine { get; set; }

    /// <summary>
    /// Indică dacă mesajul conține atașamente disponibile.
    /// </summary>
    public bool HasAttachments { get; set; }

    /// <summary>
    /// Numărul atașamentelor de tip imagine.
    /// </summary>
    public int ImageCount { get; set; }

    /// <summary>
    /// Numărul atașamentelor de tip document.
    /// </summary>
    public int DocumentCount { get; set; }

    /// <summary>
    /// Indică dacă mesajul a fost editat.
    /// </summary>
    public bool IsEdited { get; set; }

    /// <summary>
    /// Indică dacă mesajul a fost șters.
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Data și ora UTC la care mesajul a fost trimis.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Versiunea curentă a mesajului.
    /// </summary>
    public long Version { get; set; }
}