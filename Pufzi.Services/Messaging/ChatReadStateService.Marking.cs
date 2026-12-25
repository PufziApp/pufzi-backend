using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pufzi.Contracts.Messaging.Requests;
using Pufzi.Contracts.Messaging.Responses;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;
using Pufzi.Services.Messaging.Outbox;

namespace Pufzi.Services.Messaging;

public sealed partial class ChatReadStateService
{
    public async Task<MarkMessagesAsReadResponse>
        MarkMessagesAsReadAsync(
            ChatActorContext actor,
            Guid conversationId,
            MarkMessagesAsReadRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateConversationId(conversationId);

        if (request.LastReadSequence < 1)
        {
            throw new ArgumentException(
                "Secvența mesajelor citite trebuie să fie pozitivă.");
        }

        var initialParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var businessId =
            initialParticipant.Conversation.BusinessId;

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        await _chatMembershipService.LockBusinessAsync(
            businessId,
            cancellationToken);

        var conversation =
            await LockConversationAsync(
                businessId,
                conversationId,
                cancellationToken);

        var authorizedParticipant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        var participant =
            await LockParticipantAsync(
                conversationId,
                authorizedParticipant.Id,
                cancellationToken);

        if (!participant.IsActive ||
            participant.LeftAt.HasValue)
        {
            throw new UnauthorizedAccessException(
                "Participantul nu mai are acces la conversație.");
        }

        if (participant.JoinedAt !=
            initialParticipant.JoinedAt)
        {
            throw new InvalidOperationException(
                "Participarea la conversație s-a modificat. " +
                "Reîncarcă istoricul mesajelor.");
        }

        if (request.LastReadSequence <
            participant.VisibleFromSequence)
        {
            throw new ArgumentException(
                "Secvența solicitată nu este vizibilă " +
                "participantului curent.");
        }

        if (request.LastReadSequence >
            conversation.LastMessageSequence)
        {
            throw new ArgumentException(
                "Secvența solicitată depășește " +
                "ultimul mesaj al conversației.");
        }

        var wasUpdated =
            request.LastReadSequence >
                participant.LastReadSequence;

        if (wasUpdated)
        {
            var messageExists =
                await _dbContext.ChatMessages
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.ConversationId ==
                                conversation.Id &&
                            x.Sequence ==
                                request.LastReadSequence,
                        cancellationToken);

            if (!messageExists)
            {
                throw new KeyNotFoundException(
                    "Secvența mesajului nu a fost găsită.");
            }

            var nowUtc = DateTime.UtcNow;

            participant.LastReadSequence =
                request.LastReadSequence;

            participant.LastReadAt = nowUtc;

            participant.UpdatedAt = nowUtc;

            _chatOutboxWriter.Enqueue(
                new ChatOutboxWriteRequest
                {
                    ConversationId = conversation.Id,

                    Type = ChatEventType.MessagesRead,

                    Data = new Dictionary<string, string>
                    {
                        ["ParticipantId"] =
                            participant.Id.ToString("D"),

                        ["LastReadSequence"] =
                            participant.LastReadSequence
                                .ToString(
                                    CultureInfo.InvariantCulture)
                    }
                });

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        var readState =
            await BuildReadStateAsync(
                conversation,
                participant,
                cancellationToken);

        var response = new MarkMessagesAsReadResponse
        {
            WasUpdated = wasUpdated,

            ReadState = readState
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    private async Task<Conversation> LockConversationAsync(
        Guid businessId,
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Blocarea conversației necesită " +
                "o tranzacție activă.");
        }

        var conversations =
            await _dbContext.Conversations
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "Conversations"
                    WHERE "Id" = {conversationId}
                      AND "BusinessId" = {businessId}
                    FOR UPDATE
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        return conversations.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");
    }

    private async Task<ConversationParticipant>
        LockParticipantAsync(
            Guid conversationId,
            Guid participantId,
            CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Blocarea participantului necesită " +
                "o tranzacție activă.");
        }

        var participants =
            await _dbContext.ConversationParticipants
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "ConversationParticipants"
                    WHERE "Id" = {participantId}
                      AND "ConversationId" = {conversationId}
                    FOR UPDATE
                    """)
                .AsTracking()
                .ToListAsync(cancellationToken);

        return participants.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Participantul nu a fost găsit.");
    }

    private async Task<ConversationReadStateResponse>
        BuildReadStateAsync(
            Conversation conversation,
            ConversationParticipant participant,
            CancellationToken cancellationToken)
    {
        var unreadMessages = GetUnreadMessages(
            conversation,
            participant);

        var unreadCount =
            await unreadMessages.CountAsync(
                cancellationToken);

        var firstUnreadSequence =
            await unreadMessages
                .OrderBy(x => x.Sequence)
                .Select(x => (long?)x.Sequence)
                .FirstOrDefaultAsync(cancellationToken);

        return new ConversationReadStateResponse
        {
            ConversationId = conversation.Id,

            ParticipantId = participant.Id,

            VisibleFromSequence =
                participant.VisibleFromSequence,

            LastReadSequence =
                participant.LastReadSequence,

            LastMessageSequence =
                conversation.LastMessageSequence,

            FirstUnreadSequence = firstUnreadSequence,

            UnreadCount = unreadCount,

            LastReadAt = participant.LastReadAt
        };
    }
}