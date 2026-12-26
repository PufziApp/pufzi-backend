using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageReactionService
{
    private static void ValidateIdentifiers(
        Guid conversationId,
        Guid messageId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(conversationId));
        }

        if (messageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului este invalid.",
                nameof(messageId));
        }
    }

    private static void RequireMessageNotDeleted(
        ChatMessage message)
    {
        if (message.DeletedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Nu poți modifica reacțiile unui mesaj șters.");
        }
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
                .AsTracking()
                .ToListAsync(cancellationToken);

        return conversations.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Conversația nu a fost găsită.");
    }

    private async Task<ChatMessage> LockVisibleMessageAsync(
        Conversation conversation,
        ConversationParticipant participant,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Blocarea mesajului necesită " +
                "o tranzacție activă.");
        }

        var messages =
            await _dbContext.ChatMessages
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM "ChatMessages"
                    WHERE "Id" = {messageId}
                      AND "ConversationId" = {conversation.Id}
                      AND "Sequence" >= {participant.VisibleFromSequence}
                      AND "Sequence" <= {conversation.LastMessageSequence}
                    FOR UPDATE
                    """)
                .AsTracking()
                .ToListAsync(cancellationToken);

        return messages.SingleOrDefault()
            ?? throw new KeyNotFoundException(
                "Mesajul nu a fost găsit.");
    }

    private async Task<(
        Conversation Conversation,
        ConversationParticipant Participant,
        ChatMessage Message)>
        LockReactionContextAsync(
            ChatActorContext actor,
            ConversationParticipant initialParticipant,
            Guid messageId,
            CancellationToken cancellationToken)
    {
        var businessId =
            initialParticipant.Conversation.BusinessId;

        var conversationId =
            initialParticipant.ConversationId;

        await _chatMembershipService.LockBusinessAsync(
            businessId,
            cancellationToken);

        var conversation =
            await LockConversationAsync(
                businessId,
                conversationId,
                cancellationToken);

        var participant =
            await _chatAccessService
                .RequireConversationAccessAsync(
                    actor,
                    conversationId,
                    cancellationToken);

        if (participant.Id != initialParticipant.Id ||
            participant.JoinedAt != initialParticipant.JoinedAt)
        {
            throw new InvalidOperationException(
                "Participarea la conversație s-a modificat. " +
                "Reîncarcă istoricul mesajelor.");
        }

        var message =
            await LockVisibleMessageAsync(
                conversation,
                participant,
                messageId,
                cancellationToken);

        RequireMessageNotDeleted(message);

        return (conversation, participant, message);
    }
}