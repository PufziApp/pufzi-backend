namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile agregate despre reacțiile
/// de același tip asociate unui mesaj.
/// </summary>
public class MessageReactionSummaryResponse
{
    /// <summary>
    /// Caracterul emoji utilizat pentru reacție.
    /// </summary>
    public string Emoji { get; set; } = string.Empty;

    /// <summary>
    /// Numărul participanților care au utilizat
    /// această reacție.
    /// </summary>
    public int Count { get; set; }

    /// <summary>
    /// Indică dacă participantul curent
    /// a utilizat această reacție.
    /// </summary>
    public bool IsMine { get; set; }
}