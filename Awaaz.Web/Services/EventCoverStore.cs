using Azure;
using Azure.Storage.Blobs.Models;

namespace Awaaz.Web.Services;

// A single private object per event. No public container permissions or schema changes.
public sealed class EventCoverStore(IProtectedFileStorage storage)
{
    private static string Key(Guid id) => $"event-{id:N}.cover";

    private static string? ImageType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 255, 216, 255 })) return "image/jpeg";
        if (bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)) return "image/gif";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8)) return "image/webp";
        return null;
    }

    public async Task SaveAsync(Guid id, IFormFile file, CancellationToken token)
    {
        if (file.Length is < 12 or > 52_428_800)
            throw new InvalidDataException("Choose an image up to 50 MB.");
        await using var source = file.OpenReadStream();
        var header = new byte[12];
        await source.ReadExactlyAsync(header, token);
        var type = ImageType(header);
        var expected = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => null
        };
        if (type is null || type != expected || type != file.ContentType)
            throw new InvalidDataException("Choose a valid JPEG, PNG, GIF or WebP image.");

        source.Position = 0;
        if (storage is AzureBlobFileStorage azure)
        {
            await azure.Container.GetBlobClient(Key(id)).UploadAsync(source, new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = type }
            }, token);
            return;
        }

        var path = ((LocalProtectedFileStorage)storage).CoverPath(Key(id));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            await using (var target = File.Create(temp))
                await source.CopyToAsync(target, token);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    public async Task<(Stream Content, string Type)?> ReadAsync(Guid id, CancellationToken token)
    {
        if (storage is AzureBlobFileStorage azure)
        {
            try
            {
                var result = await azure.Container.GetBlobClient(Key(id)).DownloadStreamingAsync(cancellationToken: token);
                return (result.Value.Content, result.Value.Details.ContentType);
            }
            catch (RequestFailedException ex) when (ex.Status == 404) { return null; }
        }
        var stream = await storage.OpenReadAsync(Key(id), token);
        if (stream is null) return null;
        try
        {
            var header = new byte[12];
            await stream.ReadExactlyAsync(header, token);
            stream.Position = 0;
            return (stream, ImageType(header) ?? "application/octet-stream");
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }

    public Task<bool> DeleteAsync(Guid id) => storage.DeleteAsync(Key(id), CancellationToken.None);
}
