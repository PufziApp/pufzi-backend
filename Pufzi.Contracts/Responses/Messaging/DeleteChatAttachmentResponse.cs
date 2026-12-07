namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul operațiunii de eliminare
/// a unui atașament care nu a fost asociat unui mesaj.
/// </summary>
public class DeleteChatAttachmentResponse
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
    /// Indică dacă atașamentul a fost marcat
    /// ca șters în cadrul operațiunii curente.
    /// </summary>
    public bool WasDeleted { get; set; }

    /// <summary>
    /// Starea curentă a atașamentului.
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Data și ora UTC la care atașamentul a fost șters.
    /// </summary>
    public DateTime? DeletedAt { get; set; }
}