namespace Pufzi.Infrastructure.Storage;

public interface IPrivateBlobStorageService
{
    Task EnsureContainerAsync(
        CancellationToken cancellationToken = default);

    Task UploadAsync(
        Stream content,
        string blobName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<PrivateBlobDownloadResult> DownloadAsync(
        string blobName,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string blobName,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteIfExistsAsync(
        string blobName,
        CancellationToken cancellationToken = default);
}