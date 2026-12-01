namespace Pufzi.Api.Hubs;

/// <summary>
/// Generează identificatorii grupurilor SignalR
/// asociate sesiunilor de autentificare.
/// </summary>
internal static class NotificationSessionGroup
{
    public static string GetName(
        Guid userId,
        Guid sessionId)
    {
        return $"notifications:{userId:D}:{sessionId:D}";
    }
}