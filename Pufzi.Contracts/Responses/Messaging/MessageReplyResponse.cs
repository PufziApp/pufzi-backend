namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile de previzualizare
/// ale unui mesaj la care s-a răspuns.
/// </summary>
public class MessageReplyResponse
{
    /// <summary>
    /// Identificatorul unic al mesajului original.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Numărul de secvență al mesajului original.
    /// </summary>
    public long Sequence { get; set; }

    /// <summary>
    /// Numele afișat al expeditorului
    /// mesajului original.
    /// </summary>
    public string SenderDisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Textul de previzualizare al mesajului original,
    /// dacă acesta este disponibil.
    /// </summary>
    public string? ContentPreview { get; set; }

    /// <summary>
    /// Indică dacă mesajul original
    /// conține atașamente disponibile.
    /// </summary>
    public bool HasAttachments { get; set; }

    /// <summary>
    /// Numărul atașamentelor de tip imagine
    /// din mesajul original.
    /// </summary>
    public int ImageCount { get; set; }

    /// <summary>
    /// Numărul atașamentelor de tip document
    /// din mesajul original.
    /// </summary>
    public int DocumentCount { get; set; }

    /// <summary>
    /// Indică dacă mesajul original a fost șters.
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Indică dacă mesajul original a fost trimis
    /// de participantul curent.
    /// </summary>
    public bool IsMine { get; set; }
}