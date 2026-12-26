namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile unei reacții
/// asociate unui mesaj.
/// </summary>
public class MessageReactionResponse
{
    /// <summary>
    /// Identificatorul unic al reacției.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificatorul unic al mesajului
    /// căruia îi aparține reacția.
    /// </summary>
    public Guid MessageId { get; set; }

    /// <summary>
    /// Caracterul sau secvența emoji utilizată
    /// pentru reacție.
    /// </summary>
    public string Emoji { get; set; } = string.Empty;

    /// <summary>
    /// Informațiile despre participantul
    /// care a adăugat reacția.
    /// </summary>
    public MessageSenderResponse Participant { get; set; } = new();

    /// <summary>
    /// Indică dacă reacția aparține
    /// participantului curent.
    /// </summary>
    public bool IsMine { get; set; }

    /// <summary>
    /// Data și ora UTC la care reacția a fost adăugată.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Data și ora UTC a ultimei actualizări
    /// a reacției.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
}