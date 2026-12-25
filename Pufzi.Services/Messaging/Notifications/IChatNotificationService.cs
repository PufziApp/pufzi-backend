using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging.Notifications;

public interface IChatNotificationService
{
    Task<ChatNotificationContext?> PrepareAsync(
        ChatOutbox outboxEvent,
        CancellationToken cancellationToken = default);

    Task<int> PublishAsync(
        ChatNotificationContext context,
        CancellationToken cancellationToken = default);
}