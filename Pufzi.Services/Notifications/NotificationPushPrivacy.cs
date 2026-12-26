namespace Pufzi.Services.Notifications;

/// <summary>
/// Furnizează mesaje push fără informații
/// personale despre utilizator sau rezervare.
/// </summary>
internal static class NotificationPushPrivacy
{
    public static string GetMessage(string? language)
    {
        return language switch
        {
            "en" =>
                "Open Pufzi to view the notification details.",

            "hu" =>
                "Nyisd meg a Pufzi alkalmazást a részletekért.",

            _ =>
                "Deschide Pufzi pentru a vedea detaliile notificării."
        };
    }
}