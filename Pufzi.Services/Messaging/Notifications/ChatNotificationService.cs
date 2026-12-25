using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Notifications;

namespace Pufzi.Services.Messaging.Notifications;

public sealed class ChatNotificationService
    : IChatNotificationService
{
    private readonly PufziDbContext
        _dbContext;

    private readonly TimeProvider
        _timeProvider;

    private readonly INotificationPublisher
        _notificationPublisher;

    public ChatNotificationService(
        PufziDbContext dbContext,
        TimeProvider timeProvider,
        INotificationPublisher notificationPublisher)
    {
        _dbContext = dbContext;

        _timeProvider = timeProvider;

        _notificationPublisher =
            notificationPublisher;
    }

    public async Task<ChatNotificationContext?>
        PrepareAsync(
            ChatOutbox outboxEvent,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            outboxEvent);

        if (outboxEvent.Type !=
                ChatEventType.MessageCreated)
        {
            return null;
        }

        if (outboxEvent.ConversationId == Guid.Empty ||
            !outboxEvent.ChatMessageId.HasValue ||
            outboxEvent.ChatMessageId.Value == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Invalid chat notification event.");
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var oldestAllowedCreatedAt =
            nowUtc.Subtract(
                ChatNotificationPayload.MaximumAge);

        var message =
            await _dbContext.ChatMessages
                .AsNoTracking()
                .Where(x =>
                    x.Id == outboxEvent.ChatMessageId.Value &&
                    x.ConversationId ==
                        outboxEvent.ConversationId &&
                    x.DeletedAt == null &&
                    x.CreatedAt > oldestAllowedCreatedAt &&
                    x.Sequence > 0 &&
                    (
                        x.Conversation.Type ==
                            ConversationType.CustomerBusiness ||
                        x.Conversation.Type ==
                            ConversationType.BusinessTeam
                    ))
                .Select(x => new
                {
                    x.Id,

                    x.ConversationId,

                    x.SenderUserId,

                    x.Sequence,

                    x.CreatedAt,

                    x.Conversation.BusinessId,

                    ConversationType =
                        x.Conversation.Type
                })
                .SingleOrDefaultAsync(
                    cancellationToken);

        if (message is null)
        {
            return null;
        }

        var payload =
            new ChatNotificationPayload(
                message.ConversationId,
                message.Id,
                message.CreatedAt);

        if (payload.ExpiresAtUtc <=
            _timeProvider.GetUtcNow().UtcDateTime)
        {
            return null;
        }

        return new ChatNotificationContext
        {
            Payload = payload,

            BusinessId =
                message.BusinessId,

            SenderUserId =
                message.SenderUserId,

            MessageSequence =
                message.Sequence,

            ConversationType =
                message.ConversationType
        };
    }

    public async Task<int> PublishAsync(
        ChatNotificationContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Chat notification publishing requires " +
                "an active transaction.");
        }

        var nowUtc =
            _timeProvider.GetUtcNow().UtcDateTime;

        var recipientIds =
            await ChatNotificationRecipientQuery
                .GetEligibleUserIds(
                    _dbContext,
                    context.Payload,
                    context.BusinessId,
                    nowUtc)
                .ToListAsync(cancellationToken);

        var publishedCount = 0;

        foreach (var recipientId in recipientIds)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            if (context.Payload.ExpiresAtUtc <=
                _timeProvider.GetUtcNow().UtcDateTime)
            {
                break;
            }

            await _notificationPublisher.PublishAsync(
                new NotificationPublishRequest
                {
                    UserId = recipientId,

                    Type =
                        NotificationType.ChatMessageReceived,

                    IdempotencyKey =
                        context.Payload.IdempotencyKey,

                    BusinessId =
                        context.BusinessId,

                    BookingId = null,

                    Data =
                        context.Payload.ToData()
                },
                cancellationToken);

            publishedCount++;
        }

        return publishedCount;
    }
}