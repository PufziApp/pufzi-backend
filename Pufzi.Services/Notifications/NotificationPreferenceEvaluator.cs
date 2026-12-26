using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Notifications;

/// <summary>
/// Verifică dacă preferințele utilizatorului
/// permit trimiterea unei notificări push.
/// </summary>
internal static class NotificationPreferenceEvaluator
{
    public static bool IsPushAllowed(
        NotificationType type,
        NotificationPreference? preferences)
    {
        if (preferences is not null &&
            !preferences.PushEnabled)
        {
            return false;
        }

        return type switch
        {
            NotificationType.BookingCreated or
            NotificationType.BookingConfirmed or
            NotificationType.BookingRejected or
            NotificationType.BookingCancelledByCustomer or
            NotificationType.BookingCancelledBySalon or
            NotificationType.BookingChangeRequested or
            NotificationType.BookingChangeApproved or
            NotificationType.BookingChangeRejected =>
                preferences?.BookingNotificationsEnabled
                    ?? true,

            NotificationType.BookingReminder24Hours or
            NotificationType.BookingReminder2Hours =>
                preferences?.ReminderNotificationsEnabled
                    ?? true,

            NotificationType.ReviewCreated or
            NotificationType.ReviewReplied =>
                preferences?.ReviewNotificationsEnabled
                    ?? true,

            NotificationType.TeamInvitationReceived =>
                preferences?.TeamNotificationsEnabled
                    ?? true,

            NotificationType.LeaveRequested or
            NotificationType.LeaveApproved or
            NotificationType.LeaveRejected or
            NotificationType.LeaveRevoked =>
                preferences?.LeaveNotificationsEnabled
                    ?? true,

            NotificationType.ChatMessageReceived => true,

            _ => false
        };
    }
}