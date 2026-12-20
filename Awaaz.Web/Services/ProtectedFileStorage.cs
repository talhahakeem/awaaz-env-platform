namespace Awaaz.Web.Services;

public sealed record StoredFile(string StorageKey, string OriginalFileName, string ContentType, long Length);

public interface IProtectedFileStorage
{
    Task<StoredFile> SaveAsync(Stream content, string storageExtension, string originalFileName, string contentType, long length, CancellationToken cancellationToken);
    Task<StoredFile> SaveImageAsync(Stream content, string originalFileName, string contentType, long length, CancellationToken cancellationToken);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken);
}

public sealed class LocalProtectedFileStorage(IConfiguration configuration, IWebHostEnvironment environment)
    : IProtectedFileStorage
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

    private readonly string rootPath = Path.GetFullPath(
        configuration["EvidenceStorage:RootPath"]
        ?? Path.Combine(environment.ContentRootPath, "App_Data", "Evidence"));

    public async Task<StoredFile> SaveAsync(
        Stream content,
        string storageExtension,
        string originalFileName,
        string contentType,
        long length,
        CancellationToken cancellationToken)
    {
        if (length <= 0 || length > MaximumFileSize ||
            string.IsNullOrWhiteSpace(storageExtension) ||
            storageExtension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.GetFileName(storageExtension) != storageExtension)
        {
            throw new InvalidDataException("The protected file metadata is invalid.");
        }

        Directory.CreateDirectory(rootPath);
        var storageKey = $"{Guid.NewGuid():N}{storageExtension.ToLowerInvariant()}";
        var destinationPath = GetSafePath(storageKey);
        await using var output = new FileStream(
            destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
        await content.CopyToAsync(output, cancellationToken);
        return new StoredFile(storageKey, Path.GetFileName(originalFileName), contentType, length);
    }

    public async Task<StoredFile> SaveImageAsync(
        Stream content,
        string originalFileName,
        string contentType,
        long length,
        CancellationToken cancellationToken)
    {
        if (length <= 0 || length > MaximumFileSize)
        {
            throw new InvalidDataException("The image must be between 1 byte and 50 MB.");
        }

        var extension = Path.GetExtension(originalFileName);
        if (!AllowedTypes.TryGetValue(extension, out var expectedContentType) ||
            !string.Equals(expectedContentType, contentType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Only JPEG, PNG, GIF, and WebP images are supported.");
        }

        var buffered = new MemoryStream();
        var header = new byte[12];
        var headerLength = await content.ReadAsync(header, cancellationToken);
        if (!IsSupportedImage(header, headerLength, expectedContentType))
        {
            throw new InvalidDataException("The uploaded file is not a valid image of the declared type.");
        }

        await buffered.WriteAsync(header.AsMemory(0, headerLength), cancellationToken);
        await content.CopyToAsync(buffered, cancellationToken);
        buffered.Position = 0;
        return await SaveAsync(
            buffered, extension, originalFileName, expectedContentType, length, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = GetSafePath(storageKey);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken) =>
        Task.FromResult(File.Exists(GetSafePath(storageKey)));

    public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = GetSafePath(storageKey);
        if (!File.Exists(path)) return Task.FromResult(false);
        File.Delete(path);
        return Task.FromResult(true);
    }

    internal string CoverPath(string key) => GetSafePath(key);

    private string GetSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) ||
            storageKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.GetFileName(storageKey) != storageKey)
        {
            throw new InvalidDataException("The storage key is invalid.");
        }

        var path = Path.GetFullPath(Path.Combine(rootPath, storageKey));
        if (!path.StartsWith(rootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The storage key is outside protected storage.");
        }

        return path;
    }

    private static bool IsSupportedImage(byte[] header, int length, string contentType) =>
        contentType switch
        {
            "image/jpeg" => length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            "image/png" => length >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/gif" => length >= 6 &&
                           (header[..6].SequenceEqual("GIF87a"u8.ToArray()) ||
                            header[..6].SequenceEqual("GIF89a"u8.ToArray())),
            "image/webp" => length >= 12 &&
                            header[..4].SequenceEqual("RIFF"u8.ToArray()) &&
                            header[8..12].SequenceEqual("WEBP"u8.ToArray()),
            _ => false
        };
}
