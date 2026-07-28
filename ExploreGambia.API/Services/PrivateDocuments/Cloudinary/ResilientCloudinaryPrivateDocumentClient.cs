namespace ExploreGambia.API.Services.PrivateDocuments.Cloudinary;

internal sealed class ResilientCloudinaryPrivateDocumentClient(
    ICloudinaryPrivateDocumentTransport inner)
    : ICloudinaryPrivateDocumentClient
{
    private const int MaximumAttempts = 3;

    public async Task<CloudinaryUploadResponse> UploadAsync(
        CloudinaryUploadRequest request,
        CancellationToken cancellationToken)
    {
        // Uploads are deliberately never retried: the first request may have
        // created the deterministic public_id even if its response was lost.
        try
        {
            return await inner.UploadAsync(request, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            await TryCleanupUncertainUploadAsync(request.PublicId);
            throw;
        }
    }

    public Task<CloudinaryReadResponse> OpenReadAsync(
        string publicId,
        CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(
            token => inner.OpenReadAsync(publicId, token),
            cancellationToken);

    public Task<CloudinaryDeleteResponse> DeleteAsync(
        CloudinaryDeleteRequest request,
        CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(
            token => inner.DeleteAsync(request, token),
            cancellationToken);

    private async Task TryCleanupUncertainUploadAsync(string publicId)
    {
        try
        {
            await ExecuteWithRetryAsync(
                token => inner.DeleteAsync(
                    new CloudinaryDeleteRequest(publicId),
                    token),
                CancellationToken.None);
        }
        catch
        {
            // Preserve the upload failure. A deterministic public_id allows a
            // later reconciler or explicit delete to repeat cleanup safely.
        }
    }

    private static async Task<T> ExecuteWithRetryAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await operation(cancellationToken);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }
            catch (Exception exception)
                when (attempt < MaximumAttempts &&
                      IsTransient(exception) &&
                      !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(25 * attempt),
                    cancellationToken);
            }
        }
    }

    private static bool IsTransient(Exception exception) =>
        exception is HttpRequestException or IOException or TimeoutException;
}
