namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile agregate despre mesajele
/// și conversațiile necitite din contextul curent.
/// </summary>
public class UnreadMessageCountResponse
{
    /// <summary>
    /// Numărul total al mesajelor necitite
    /// din contextul curent.
    /// </summary>
    public int TotalUnreadCount { get; set; }

    /// <summary>
    /// Numărul conversațiilor care conțin
    /// cel puțin un mesaj necitit.
    /// </summary>
    public int UnreadConversationCount { get; set; }

    /// <summary>
    /// Numărul mesajelor necitite din conversațiile
    /// dintre clienți și business-uri.
    /// </summary>
    public int CustomerBusinessUnreadCount { get; set; }

    /// <summary>
    /// Numărul mesajelor necitite
    /// din channel-ul intern al echipei.
    /// </summary>
    public int BusinessTeamUnreadCount { get; set; }

    /// <summary>
    /// Numărul mesajelor necitite
    /// din conversațiile arhivate.
    /// </summary>
    public int ArchivedUnreadCount { get; set; }

    /// <summary>
    /// Data și ora UTC la care au fost calculate
    /// contoarele mesajelor necitite.
    /// </summary>
    public DateTime CalculatedAt { get; set; }
}