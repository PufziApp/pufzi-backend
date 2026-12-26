using System.Text.Json;
using System.Text.RegularExpressions;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

public sealed class NotificationLocalizationService
    : INotificationLocalizationService
{
    private static readonly Regex PlaceholderRegex = new(
        @"\{([a-zA-Z][a-zA-Z0-9]*)\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<
        NotificationType,
        Translation> Templates =
        new Dictionary<NotificationType, Translation>
        {
            [NotificationType.BookingCreated] = new(
                new(
                    "Programare nouă",
                    "Ai primit o programare nouă pentru {petName}."),
                new(
                    "New booking",
                    "You received a new booking for {petName}."),
                new(
                    "Új időpontfoglalás",
                    "Új időpontfoglalás érkezett {petName} számára.")
            ),

            [NotificationType.BookingConfirmed] = new(
                new(
                    "Programare confirmată",
                    "{businessName} a confirmat programarea pentru {petName}."),
                new(
                    "Booking confirmed",
                    "{businessName} confirmed the booking for {petName}."),
                new(
                    "Időpont megerősítve",
                    "A(z) {businessName} megerősítette {petName} időpontfoglalását.")
            ),

            [NotificationType.BookingRejected] = new(
                new(
                    "Programare respinsă",
                    "{businessName} a respins programarea pentru {petName}."),
                new(
                    "Booking rejected",
                    "{businessName} rejected the booking for {petName}."),
                new(
                    "Időpont elutasítva",
                    "A(z) {businessName} elutasította {petName} időpontfoglalását.")
            ),

            [NotificationType.BookingCancelledByCustomer] = new(
                new(
                    "Programare anulată",
                    "Clientul a anulat programarea pentru {petName}."),
                new(
                    "Booking cancelled",
                    "The customer cancelled the booking for {petName}."),
                new(
                    "Időpont lemondva",
                    "Az ügyfél lemondta {petName} időpontját.")
            ),

            [NotificationType.BookingCancelledBySalon] = new(
                new(
                    "Programare anulată",
                    "{businessName} a anulat programarea pentru {petName}."),
                new(
                    "Booking cancelled",
                    "{businessName} cancelled the booking for {petName}."),
                new(
                    "Időpont lemondva",
                    "A(z) {businessName} lemondta {petName} időpontját.")
            ),

            [NotificationType.BookingChangeRequested] = new(
                new(
                    "Solicitare de modificare",
                    "Ai primit o solicitare de modificare a programării pentru {petName}."),
                new(
                    "Booking change requested",
                    "You received a booking change request for {petName}."),
                new(
                    "Időpont-módosítási kérelem",
                    "Módosítási kérelem érkezett {petName} időpontjához.")
            ),

            [NotificationType.BookingChangeApproved] = new(
                new(
                    "Modificare aprobată",
                    "Modificarea programării pentru {petName} a fost aprobată."),
                new(
                    "Booking change approved",
                    "The booking change for {petName} was approved."),
                new(
                    "Időpont-módosítás jóváhagyva",
                    "Jóváhagyták {petName} időpontjának módosítását.")
            ),

            [NotificationType.BookingChangeRejected] = new(
                new(
                    "Modificare respinsă",
                    "Modificarea programării pentru {petName} a fost respinsă."),
                new(
                    "Booking change rejected",
                    "The booking change for {petName} was rejected."),
                new(
                    "Időpont-módosítás elutasítva",
                    "Elutasították {petName} időpontjának módosítását.")
            ),

            [NotificationType.BookingReminder24Hours] = new(
                new(
                    "Reminder programare – 24 de ore",
                    "Reminder pentru programarea lui {petName} la {businessName}."),
                new(
                    "Booking reminder – 24 hours",
                    "A reminder for {petName}'s appointment at {businessName}."),
                new(
                    "Időpont-emlékeztető – 24 óra",
                    "Emlékeztető {petName} időpontjára a(z) {businessName} szalonban.")
            ),

            [NotificationType.BookingReminder2Hours] = new(
                new(
                    "Reminder programare – 2 ore",
                    "Reminder pentru programarea lui {petName} la {businessName}."),
                new(
                    "Booking reminder – 2 hours",
                    "A reminder for {petName}'s appointment at {businessName}."),
                new(
                    "Időpont-emlékeztető – 2 óra",
                    "Emlékeztető {petName} időpontjára a(z) {businessName} szalonban.")
            ),

            [NotificationType.ReviewCreated] = new(
                new(
                    "Recenzie nouă",
                    "Ai primit o recenzie nouă pentru {businessName}."),
                new(
                    "New review",
                    "You received a new review for {businessName}."),
                new(
                    "Új értékelés",
                    "Új értékelés érkezett a(z) {businessName} számára.")
            ),

            [NotificationType.ReviewReplied] = new(
                new(
                    "Răspuns la recenzie",
                    "{businessName} a răspuns la recenzia ta."),
                new(
                    "Review reply",
                    "{businessName} replied to your review."),
                new(
                    "Válasz az értékelésre",
                    "A(z) {businessName} válaszolt az értékelésedre.")
            ),

            [NotificationType.TeamInvitationReceived] = new(
                new(
                    "Invitație în echipă",
                    "Ai primit o invitație în echipa {businessName}."),
                new(
                    "Team invitation",
                    "You received an invitation to join the {businessName} team."),
                new(
                    "Csapatmeghívás",
                    "Meghívást kaptál a(z) {businessName} csapatába.")
            ),

            [NotificationType.LeaveRequested] = new(
                new(
                    "Solicitare de concediu",
                    "{employeeName} a trimis o solicitare de concediu."),
                new(
                    "Leave request",
                    "{employeeName} submitted a leave request."),
                new(
                    "Szabadságkérelem",
                    "{employeeName} szabadságkérelmet nyújtott be.")
            ),

            [NotificationType.LeaveApproved] = new(
                new(
                    "Concediu aprobat",
                    "Solicitarea ta de concediu a fost aprobată."),
                new(
                    "Leave approved",
                    "Your leave request was approved."),
                new(
                    "Szabadság jóváhagyva",
                    "A szabadságkérelmedet jóváhagyták.")
            ),

            [NotificationType.LeaveRejected] = new(
                new(
                    "Concediu respins",
                    "Solicitarea ta de concediu a fost respinsă."),
                new(
                    "Leave rejected",
                    "Your leave request was rejected."),
                new(
                    "Szabadság elutasítva",
                    "A szabadságkérelmedet elutasították.")
            ),

            [NotificationType.LeaveRevoked] = new(
                new(
                    "Concediu revocat",
                    "Aprobarea concediului tău a fost revocată."),
                new(
                    "Leave revoked",
                    "Your leave approval was revoked."),
                new(
                    "Szabadság visszavonva",
                    "A szabadságod jóváhagyását visszavonták.")
            ),

            [NotificationType.ChatMessageReceived] = new(
                new(
                    "Mesaj nou",
                    "Ai primit un mesaj nou în Pufzi."),
                new(
                    "New message",
                    "You received a new message in Pufzi."),
                new(
                    "Új üzenet",
                    "Új üzeneted érkezett a Pufzi alkalmazásban.")
            )
        };

    public LocalizedNotification Localize(
        NotificationType type,
        string? dataJson,
        string? language)
    {
        var normalizedLanguage = NormalizeLanguage(language);

        if (!Templates.TryGetValue(type, out var translation))
            return GetFallback(normalizedLanguage);

        var template = normalizedLanguage switch
        {
            "en" => translation.En,
            "hu" => translation.Hu,
            _ => translation.Ro
        };

        if (!TryReadData(dataJson, out var data))
            return GetFallback(normalizedLanguage);

        var missingValue = false;

        string ReplacePlaceholders(string value)
        {
            return PlaceholderRegex.Replace(value, match =>
            {
                var key = match.Groups[1].Value;

                if (data.TryGetValue(key, out var replacement) &&
                    !string.IsNullOrWhiteSpace(replacement))
                {
                    return replacement;
                }

                missingValue = true;

                return string.Empty;
            });
        }

        var title = ReplacePlaceholders(template.Title);
        var message = ReplacePlaceholders(template.Message);

        if (missingValue)
            return GetFallback(normalizedLanguage);

        return new LocalizedNotification(title, message);
    }

    private static bool TryReadData(
        string? dataJson,
        out Dictionary<string, string> data)
    {
        data = new Dictionary<string, string>(
            StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(dataJson))
            return true;

        try
        {
            using var document = JsonDocument.Parse(dataJson);

            if (document.RootElement.ValueKind !=
                JsonValueKind.Object)
            {
                return false;
            }

            foreach (var property in
                     document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind ==
                    JsonValueKind.String)
                {
                    data[property.Name] =
                        property.Value.GetString() ?? string.Empty;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string NormalizeLanguage(string? language)
    {
        return language?.Trim().ToLowerInvariant() switch
        {
            "en" => "en",
            "hu" => "hu",
            _ => "ro"
        };
    }

    private static LocalizedNotification GetFallback(
        string language)
    {
        return language switch
        {
            "en" => new(
                "New notification",
                "Open Pufzi to view the notification details."),

            "hu" => new(
                "Új értesítés",
                "Nyisd meg a Pufzi alkalmazást a részletekért."),

            _ => new(
                "Notificare nouă",
                "Deschide Pufzi pentru a vedea detaliile notificării.")
        };
    }

    private sealed record Translation(
        LocalizedNotification Ro,
        LocalizedNotification En,
        LocalizedNotification Hu);
}