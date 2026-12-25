using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace Pufzi.Infrastructure.Storage;

public sealed class AzurePrivateBlobStorageService
    : IPrivateBlobStorageService
{
    private readonly BlobContainerClient _privateContainer;

    public AzurePrivateBlobStorageService(
        IOptions<AzureBlobStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(
                settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "Connection string-ul Azure Blob Storage " +
                "nu este configurat.");
        }

        if (string.IsNullOrWhiteSpace(
                settings.PrivateContainerName))
        {
            throw new InvalidOperationException(
                "Containerul privat nu este configurat.");
        }

        if (string.Equals(
                settings.PrivateContainerName,
                settings.PublicContainerName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Containerul privat trebuie să fie " +
                "diferit de containerul public.");
        }

        var blobServiceClient =
            new BlobServiceClient(
                settings.ConnectionString);

        _privateContainer =
            blobServiceClient.GetBlobContainerClient(
                settings.PrivateContainerName);
    }

    public async Task EnsureContainerAsync(
        CancellationToken cancellationToken = default)
    {
        await _privateContainer.CreateIfNotExistsAsync(
            PublicAccessType.None,
            cancellationToken: cancellationToken);

        var accessPolicy =
            await _privateContainer.GetAccessPolicyAsync(
                cancellationToken: cancellationToken);

        if (accessPolicy.Value.BlobPublicAccess !=
            PublicAccessType.None)
        {
            throw new InvalidOperationException(
                "Containerul destinat fișierelor private " +
                "permite acces public.");
        }
    }

    public async Task UploadAsync(
        Stream content,
        string blobName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        ValidateBlobName(blobName);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "Stream-ul nu permite citirea.",
                nameof(content));
        }

        if (string.IsNullOrWhiteSpace(contentType))
        {
            throw new ArgumentException(
                "Tipul fișierului este invalid.",
                nameof(contentType));
        }

        await EnsureContainerAsync(
            cancellationToken);

        var blobClient =
            _privateContainer.GetBlobClient(blobName);

        var uploadOptions = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders
            {
                ContentType = contentType,

                CacheControl = "private, no-store",

                ContentDisposition = "attachment"
            },

            Conditions = new BlobRequestConditions
            {
                IfNoneMatch = ETag.All
            }
        };

        await blobClient.UploadAsync(
            content,
            uploadOptions,
            cancellationToken);
    }

    public async Task<PrivateBlobDownloadResult>
        DownloadAsync(
            string blobName,
            CancellationToken cancellationToken = default)
    {
        ValidateBlobName(blobName);

        await EnsureContainerAsync(
            cancellationToken);

        var blobClient =
            _privateContainer.GetBlobClient(blobName);

        var response =
            await blobClient.DownloadStreamingAsync(
                cancellationToken: cancellationToken);

        return new PrivateBlobDownloadResult
        {
            Content = response.Value.Content,

            ContentType =
                response.Value.Details.ContentType
                ?? "application/octet-stream",

            ContentLength =
                response.Value.Details.ContentLength
        };
    }

    public async Task<bool> ExistsAsync(
        string blobName,
        CancellationToken cancellationToken = default)
    {
        ValidateBlobName(blobName);

        var blobClient =
            _privateContainer.GetBlobClient(blobName);

        var response =
            await blobClient.ExistsAsync(
                cancellationToken);

        return response.Value;
    }

    public async Task<bool> DeleteIfExistsAsync(
        string blobName,
        CancellationToken cancellationToken = default)
    {
        ValidateBlobName(blobName);

        var blobClient =
            _privateContainer.GetBlobClient(blobName);

        var response =
            await blobClient.DeleteIfExistsAsync(
                DeleteSnapshotsOption.IncludeSnapshots,
                cancellationToken: cancellationToken);

        return response.Value;
    }

    private static void ValidateBlobName(
        string blobName)
    {
        if (string.IsNullOrWhiteSpace(blobName) ||
            blobName.Length > 1024 ||
            blobName.StartsWith('/') ||
            blobName.EndsWith('/') ||
            blobName.Contains('\\') ||
            blobName.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Identificatorul fișierului este invalid.",
                nameof(blobName));
        }

        var segments = blobName.Split('/');

        if (segments.Any(segment =>
                string.IsNullOrWhiteSpace(segment) ||
                segment == "." ||
                segment == ".."))
        {
            throw new ArgumentException(
                "Calea fișierului este invalidă.",
                nameof(blobName));
        }
    }
}