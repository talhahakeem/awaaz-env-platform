namespace Awaaz.Web.Services;

public static class ProtectedUploadCleanup
{
    public static async Task PersistWithCompensationAsync(
        IProtectedFileStorage storage,
        string? storageKey,
        Func<Task> persist,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            await persist();
        }
        catch
        {
            await DeleteAfterFailureAsync(storage, storageKey, logger, cancellationToken);
            throw;
        }
    }

    public static async Task DeleteAfterFailureAsync(
        IProtectedFileStorage storage,
        string? storageKey,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) return;
        try
        {
            await storage.DeleteAsync(storageKey, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Uploaded object cleanup failed for storage key {StorageKey}.", storageKey);
        }
    }
}
