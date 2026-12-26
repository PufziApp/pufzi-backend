namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă rezultatul operațiunii de marcare
/// a mesajelor unei conversații ca fiind citite.
/// </summary>
public class MarkMessagesAsReadResponse
{
    /// <summary>
    /// Indică dacă secvența mesajelor citite
    /// a fost actualizată.
    /// </summary>
    public bool WasUpdated { get; set; }

    /// <summary>
    /// Starea curentă a citirii conversației
    /// după procesarea cererii.
    /// </summary>
    public ConversationReadStateResponse ReadState { get; set; } = new();
}