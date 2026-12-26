namespace Pufzi.Contracts.Messaging.Responses;

/// <summary>
/// Reprezintă informațiile despre un client
/// disponibil pentru conversațiile unui business.
/// </summary>
public class ChatCustomerResponse
{
    /// <summary>
    /// Identificatorul unic al utilizatorului
    /// care reprezintă clientul.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Numele afișat al clientului.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Adresa imaginii de profil a clientului,
    /// dacă aceasta este disponibilă.
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// Identificatorul conversației existente
    /// dintre client și business, dacă aceasta există.
    /// </summary>
    public Guid? ConversationId { get; set; }

    /// <summary>
    /// Indică dacă există deja o conversație
    /// între client și business.
    /// </summary>
    public bool HasConversation { get; set; }

    /// <summary>
    /// Indică dacă participantul curent poate iniția
    /// o conversație nouă cu acest client.
    /// </summary>
    public bool CanStartConversation { get; set; }

    /// <summary>
    /// Indică dacă clientul are cel puțin
    /// o programare activă la business.
    /// </summary>
    public bool HasActiveBooking { get; set; }

    /// <summary>
    /// Indică dacă clientul are cel puțin
    /// o programare finalizată la business.
    /// </summary>
    public bool HasCompletedBooking { get; set; }

    /// <summary>
    /// Data și ora UTC a celei mai recente
    /// programări finalizate, dacă aceasta există.
    /// </summary>
    public DateTime? LastCompletedBookingAt { get; set; }

    /// <summary>
    /// Data și ora UTC a următoarei
    /// programări confirmate, dacă aceasta există.
    /// </summary>
    public DateTime? NextBookingAt { get; set; }
}