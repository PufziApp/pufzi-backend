namespace Pufzi.Infrastructure.Storage;

public sealed class PrivateBlobDownloadResult
{
    public required Stream Content { get; init; }

    public required string ContentType { get; init; }

    public required long ContentLength { get; init; }
}