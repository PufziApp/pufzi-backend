using System.ComponentModel.DataAnnotations;

namespace Pufzi.Contracts.Messaging.Requests;

/// <summary>
/// Reprezintă cererea de trimitere a unui mesaj
/// în cadrul unei conversații.
/// </summary>
public class SendMessageRequest
{
    /// <summary>
    /// Identificatorul unic al mesajului, generat de client,
    /// utilizat pentru prevenirea trimiterilor duplicate.
    /// </summary>
    [Required]
    public Guid ClientMessageId { get; set; }

    /// <summary>
    /// Conținutul textual al mesajului,
    /// inclusiv eventualele caractere emoji.
    /// </summary>
    [StringLength(4000)]
    public string? Content { get; set; }

    /// <summary>
    /// Identificatorul mesajului la care se răspunde,
    /// dacă mesajul reprezintă un răspuns.
    /// </summary>
    public Guid? ReplyToMessageId { get; set; }

    /// <summary>
    /// Identificatorii atașamentelor încărcate anterior
    /// care trebuie asociate mesajului.
    /// </summary>
    [Required]
    [MaxLength(5)]
    public List<Guid> AttachmentIds { get; set; } = new();
}