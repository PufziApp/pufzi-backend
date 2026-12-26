namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile unui mesaj
/// din cadrul unei conversații.
/// </summary>
public class MessageResponse
{
    /// <summary>
    /// Identificatorul unic al mesajului.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificatorul unic al conversației
    /// căreia îi aparține mesajul.
    /// </summary>
    public Guid ConversationId { get; set; }

    /// <summary>
    /// Identificatorul mesajului generat de client,
    /// utilizat pentru sincronizare și prevenirea duplicatelor.
    /// </summary>
    public Guid ClientMessageId { get; set; }

    /// <summary>
    /// Numărul unic de secvență al mesajului
    /// în cadrul conversației.
    /// </summary>
    public long Sequence { get; set; }

    /// <summary>
    /// Informațiile despre expeditorul mesajului.
    /// </summary>
    public MessageSenderResponse Sender { get; set; } = new();

    /// <summary>
    /// Conținutul textual al mesajului,
    /// dacă acesta este disponibil.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    /// Informațiile mesajului la care s-a răspuns,
    /// dacă acesta există și este vizibil.
    /// </summary>
    public MessageReplyResponse? ReplyTo { get; set; }

    /// <summary>
    /// Lista atașamentelor disponibile
    /// asociate mesajului.
    /// </summary>
    public IReadOnlyList<MessageAttachmentResponse> Attachments { get; set; } = Array.Empty<MessageAttachmentResponse>();

    /// <summary>
    /// Lista reacțiilor asociate mesajului,
    /// grupate după caracterul emoji.
    /// </summary>
    public IReadOnlyList<MessageReactionSummaryResponse> Reactions { get; set; } = Array.Empty<MessageReactionSummaryResponse>();

    /// <summary>
    /// Indică dacă mesajul a fost trimis
    /// de participantul curent.
    /// </summary>
    public bool IsMine { get; set; }

    /// <summary>
    /// Indică dacă mesajul a fost editat.
    /// </summary>
    public bool IsEdited { get; set; }

    /// <summary>
    /// Indică dacă mesajul a fost șters.
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// poate edita mesajul.
    /// </summary>
    public bool CanEdit { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// poate șterge mesajul.
    /// </summary>
    public bool CanDelete { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// poate răspunde la mesaj.
    /// </summary>
    public bool CanReply { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// poate adăuga sau modifica o reacție la mesaj.
    /// </summary>
    public bool CanReact { get; set; }

    /// <summary>
    /// Versiunea curentă a mesajului.
    /// </summary>
    public long Version { get; set; }

    /// <summary>
    /// Data și ora UTC la care mesajul a fost trimis.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei editări a mesajului,
    /// dacă acesta a fost editat.
    /// </summary>
    public DateTime? EditedAt { get; set; }

    /// <summary>
    /// Data și ora UTC la care mesajul a fost șters,
    /// dacă acesta a fost șters.
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// Data și ora UTC până la care participantul curent
    /// poate edita mesajul, dacă este cazul.
    /// </summary>
    public DateTime? EditableUntil { get; set; }

    /// <summary>
    /// Data și ora UTC până la care participantul curent
    /// poate șterge mesajul, dacă este cazul.
    /// </summary>
    public DateTime? DeletableUntil { get; set; }
}