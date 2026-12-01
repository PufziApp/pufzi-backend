namespace Pufzi.Services.Bookings.Reminders;

public interface IBookingReminderService
{
    /// <summary>
    /// Identifică rezervările confirmate pentru care
    /// trebuie publicate remindere automate.
    /// </summary>
    Task<int> ProcessRemindersAsync(
        CancellationToken cancellationToken = default);
}