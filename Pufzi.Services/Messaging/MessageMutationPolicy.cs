namespace Pufzi.Services.Messaging;

internal static class MessageMutationPolicy
{
    public static readonly TimeSpan EditWindow =
        TimeSpan.FromMinutes(15);

    public static readonly TimeSpan DeleteWindow =
        TimeSpan.FromHours(24);

    public static DateTime GetEditableUntil(
        DateTime createdAt)
    {
        return createdAt.Add(EditWindow);
    }

    public static DateTime GetDeletableUntil(
        DateTime createdAt)
    {
        return createdAt.Add(DeleteWindow);
    }

    public static bool IsWithinEditWindow(
        DateTime createdAt,
        DateTime nowUtc)
    {
        return nowUtc < GetEditableUntil(createdAt);
    }

    public static bool IsWithinDeleteWindow(
        DateTime createdAt,
        DateTime nowUtc)
    {
        return nowUtc < GetDeletableUntil(createdAt);
    }
}