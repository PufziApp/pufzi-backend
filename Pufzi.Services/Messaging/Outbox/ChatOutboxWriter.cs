using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pufzi.Data.Database;
using Pufzi.Data.Database.Entities;
using Pufzi.Data.Database.Enums;

namespace Pufzi.Services.Messaging.Outbox;

public sealed class ChatOutboxWriter : IChatOutboxWriter
{
    private const int MaxPayloadSizeBytes = 16 * 1024;

    private readonly PufziDbContext _dbContext;

    public ChatOutboxWriter(PufziDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Guid Enqueue(ChatOutboxWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Evenimentele Messaging trebuie create în cadrul unei tranzacții active.");
        }

        if (request.ConversationId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul conversației este invalid.",
                nameof(request));
        }

        if (!Enum.IsDefined(request.Type))
        {
            throw new ArgumentException(
                "Tipul evenimentului Messaging este invalid.",
                nameof(request));
        }

        if (request.ChatMessageId == Guid.Empty)
        {
            throw new ArgumentException(
                "Identificatorul mesajului este invalid.",
                nameof(request));
        }

        var requiresMessage = RequiresMessage(request.Type);

        if (requiresMessage && !request.ChatMessageId.HasValue)
        {
            throw new ArgumentException(
                "Evenimentul necesită identificatorul unui mesaj.",
                nameof(request));
        }

        if (!requiresMessage && request.ChatMessageId.HasValue)
        {
            throw new ArgumentException(
                "Evenimentul nu trebuie asociat unui mesaj.",
                nameof(request));
        }

        ArgumentNullException.ThrowIfNull(request.Data);

        foreach (var item in request.Data)
        {
            if (string.IsNullOrWhiteSpace(item.Key))
            {
                throw new ArgumentException(
                    "Cheile datelor evenimentului sunt invalide.",
                    nameof(request));
            }

            if (item.Value is null)
            {
                throw new ArgumentException(
                    "Valorile datelor evenimentului nu pot fi null.",
                    nameof(request));
            }
        }

        var dataJson = JsonSerializer.Serialize(request.Data);

        if (Encoding.UTF8.GetByteCount(dataJson) >
            MaxPayloadSizeBytes)
        {
            throw new ArgumentException(
                "Datele evenimentului depășesc dimensiunea maximă permisă.",
                nameof(request));
        }

        var nowUtc = DateTime.UtcNow;

        var outbox = new ChatOutbox
        {
            Id = Guid.NewGuid(),
            ConversationId = request.ConversationId,
            ChatMessageId = request.ChatMessageId,
            Type = request.Type,
            DataJson = dataJson,
            CreatedAt = nowUtc,
            AvailableAt = nowUtc,
            AttemptCount = 0
        };

        _dbContext.ChatOutbox.Add(outbox);

        return outbox.Id;
    }

    private static bool RequiresMessage(ChatEventType type)
    {
        return type is
            ChatEventType.MessageCreated or
            ChatEventType.MessageEdited or
            ChatEventType.MessageDeleted or
            ChatEventType.MessageReactionAdded or
            ChatEventType.MessageReactionRemoved;
    }
}