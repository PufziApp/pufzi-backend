using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Definește serviciul de localizare a notificărilor.
/// </summary>
public interface INotificationLocalizationService
{
    LocalizedNotification Localize(
        NotificationType type,
        string? dataJson,
        string? language);
}