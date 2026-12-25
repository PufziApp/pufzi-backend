using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database.Entities;
using Pufzi.Services.Messaging.Mapping;

namespace Pufzi.Services.Messaging;

public sealed partial class MessageService
{
    private static void ValidateExpectedVersion(
        long expectedVersion)
    {
        if (expectedVersion < 1)
        {
            throw new ArgumentException(
                "Versiunea mesajului este invalidă.",
                nameof(expectedVersion));
        }
    }

    private static void RequireExpectedVersion(
        ChatMessage message,
        long expectedVersion)
    {
        if (message.Version != expectedVersion)
        {
            throw new DbUpdateConcurrencyException(
                "Mesajul a fost modificat între timp. " +
                "Reîncarcă mesajul și încearcă din nou.");
        }
    }

    private static void RequireMessageOwnership(
        ChatMessage message,
        ConversationParticipant participant)
    {
        if (!ChatParticipantIdentity.IsOwnMessage(
                message,
                participant))
        {
            throw new UnauthorizedAccessException(
                "Poți modifica doar mesajele proprii.");
        }
    }

    private static void RequireMessageNotDeleted(
        ChatMessage message)
    {
        if (message.DeletedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Mesajul a fost deja șters.");
        }
    }

    private static void RequireEditWindow(
        ChatMessage message,
        DateTime nowUtc)
    {
        if (!MessageMutationPolicy.IsWithinEditWindow(
                message.CreatedAt,
                nowUtc))
        {
            throw new InvalidOperationException(
                "Perioada permisă pentru editarea " +
                "mesajului a expirat.");
        }
    }

    private static void RequireDeleteWindow(
        ChatMessage message,
        DateTime nowUtc)
    {
        if (!MessageMutationPolicy.IsWithinDeleteWindow(
                message.CreatedAt,
                nowUtc))
        {
            throw new InvalidOperationException(
                "Perioada permisă pentru ștergerea " +
                "mesajului a expirat.");
        }
    }

    private static string ValidateEditedContent(
        string? content)
    {
        var normalizedContent =
            NormalizeMessageContent(content);

        if (normalizedContent is null)
        {
            throw new ArgumentException(
                "Conținutul mesajului nu poate fi gol.",
                nameof(content));
        }

        return normalizedContent;
    }

    private async Task<ChatMessage>
        LockVisibleMessageAsync(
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
}