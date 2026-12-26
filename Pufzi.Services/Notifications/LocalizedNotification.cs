namespace Pufzi.Services.Notifications;

/// <summary>
/// Reprezintă conținutul unei notificări traduse.
/// </summary>
public sealed record LocalizedNotification(
    string Title,
    string Message);