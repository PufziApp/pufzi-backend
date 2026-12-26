namespace Pufzi.Services.Messaging;

public sealed class ChatAttachmentDownloadResult
{
    public required Stream Content { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public required long ContentLength { get; init; }
}