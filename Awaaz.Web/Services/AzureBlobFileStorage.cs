using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace Awaaz.Web.Services;

public sealed class AzureBlobFileStorage : IProtectedFileStorage
{
    private const long MaximumFileSize = 52_428_800;
    private static readonly IReadOnlyDictionary<string, string> AllowedTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp"
        };

    private readonly BlobContainerClient container;
    internal BlobContainerClient Container => container;

    public AzureBlobFileStorage(IConfiguration configuration)
    {
        var connectionString = configuration["AzureBlobStorage:ConnectionString"];
        var containerName = configuration["AzureBlobStorage:ContainerName"];
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("AzureBlobStorage:ConnectionString is required when Storage:Provider is AzureBlob.");
        if (!IsValidContainerName(containerName))
            throw new InvalidOperationException("AzureBlobStorage:ContainerName must be a valid private blob container name.");

        container = new BlobContainerClient(connectionString, containerName);
    }

    public async Task<StoredFile> SaveAsync(
        Stream content, string storageExtension, string originalFileName, string contentType,
        long length, CancellationToken cancellationToken)
    {
        ValidateGeneralFile(storageExtension, length);
        var storageKey = $"{Guid.NewGuid():N}{storageExtension.ToLowerInvariant()}";
        var blob = container.GetBlobClient(storageKey);
        await blob.UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, cancellationToken);
        return new StoredFile(storageKey, Path.GetFileName(originalFileName), contentType, length);
    }

    public async Task<StoredFile> SaveImageAsync(
        Stream content, string originalFileName, string contentType,
        long length, CancellationToken cancellationToken)
    {
        ValidateImageMetadata(originalFileName, contentType, length);
        await using var buffered = new MemoryStream();
        var header = new byte[12];
        var headerLength = await content.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
        if (!IsSupportedImage(header, headerLength, contentType))
            throw new InvalidDataException("The uploaded file is not a valid image of the declared type.");
        if (content.CanSeek)
        {
            if (content.Length != length) throw new InvalidDataException("Invalid image size.");
            content.Position = 0;
            return await SaveAsync(content, Path.GetExtension(originalFileName), originalFileName,
                contentType, length, cancellationToken);
        }
        await buffered.WriteAsync(header.AsMemory(0, headerLength), cancellationToken);
        await content.CopyToAsync(buffered, cancellationToken);
        buffered.Position = 0;
        return await SaveAsync(buffered, Path.GetExtension(originalFileName), originalFileName,
            contentType, length, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var blob = container.GetBlobClient(ValidateStorageKey(storageKey));
        try
        {
            var response = await blob.DownloadStreamingAsync(cancellationToken: cancellationToken);
            return response.Value.Content;
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    public async Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
    {
        var blob = container.GetBlobClient(ValidateStorageKey(storageKey));
        try
        {
            return await blob.ExistsAsync(cancellationToken);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return false;
        }
    }

    public async Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var blob = container.GetBlobClient(ValidateStorageKey(storageKey));
        var response = await blob.DeleteIfExistsAsync(
            DeleteSnapshotsOption.IncludeSnapshots,
            conditions: null,
            cancellationToken: cancellationToken);
        return response.Value;
    }

    public async Task EnsureContainerAsync(CancellationToken cancellationToken = default)
    {
        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        await container.SetAccessPolicyAsync(PublicAccessType.None, cancellationToken: cancellationToken);
    }

    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return (await container.ExistsAsync(cancellationToken)).Value;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    private static void ValidateGeneralFile(string extension, long length)
    {
        if (length <= 0 || length > MaximumFileSize || string.IsNullOrWhiteSpace(extension) ||
            extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.GetFileName(extension) != extension)
            throw new InvalidDataException("The protected file metadata is invalid.");
    }

    private static void ValidateImageMetadata(string fileName, string contentType, long length)
    {
        if (length <= 0 || length > MaximumFileSize)
            throw new InvalidDataException("The image must be between 1 byte and 50 MB.");
        var extension = Path.GetExtension(fileName);
        if (!AllowedTypes.TryGetValue(extension, out var expected) ||
            !string.Equals(expected, contentType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Only JPEG, PNG, GIF, and WebP images are supported.");
    }

    private static string ValidateStorageKey(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) ||
            storageKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.GetFileName(storageKey) != storageKey)
            throw new InvalidDataException("The storage key is invalid.");
        return storageKey;
    }

    private static bool IsValidContainerName(string? value) =>
        value is { Length: >= 3 and <= 63 } &&
        value.All(character => char.IsLower(character) || char.IsDigit(character) || character == '-') &&
        value[0] != '-' &&
        value[^1] != '-' &&
        !value.Contains("--", StringComparison.Ordinal);

    private static bool IsSupportedImage(byte[] header, int length, string contentType) =>
        contentType switch
        {
            "image/jpeg" => length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            "image/png" => length >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/gif" => length >= 6 && (header[..6].SequenceEqual("GIF87a"u8.ToArray()) || header[..6].SequenceEqual("GIF89a"u8.ToArray())),
            "image/webp" => length >= 12 && header[..4].SequenceEqual("RIFF"u8.ToArray()) && header[8..12].SequenceEqual("WEBP"u8.ToArray()),
            _ => false
        };
}
