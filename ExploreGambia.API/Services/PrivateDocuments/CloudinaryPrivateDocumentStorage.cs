using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;

namespace ExploreGambia.API.Services.PrivateDocuments;

internal sealed class CloudinaryPrivateDocumentStorage(
    IPrivateDocumentValidator validator,
    IPrivateDocumentStorageKeyGenerator keyGenerator,
    ICloudinaryPrivateDocumentClient client)
    : IPrivateDocumentStorage, IPrivateDocumentStorageDeleteOutcome
{
    public async Task<StoredDocumentResult> UploadAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await using var validated = await validator.ValidateAsync(
            content, originalFileName, contentType, cancellationToken);
        var storageKey = keyGenerator.GenerateKey();
        var providerAcceptedUpload = false;

        try
        {
            var response = await client.UploadAsync(
                new CloudinaryUploadRequest(
                    validated.Content,
                    storageKey,
                    validated.ContentType),
                cancellationToken);
            providerAcceptedUpload = true;

            ValidateUploadResponse(
                response,
                storageKey,
                validated.ContentType,
                validated.SizeBytes);
            cancellationToken.ThrowIfCancellationRequested();
            return new StoredDocumentResult(
                storageKey,
                validated.ContentType,
                validated.SizeBytes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await TryDeleteUncertainUploadAsync(storageKey);
            throw;
        }
        catch (DocumentStorageException) when (providerAcceptedUpload)
        {
            await TryDeleteUncertainUploadAsync(storageKey);
            throw;
        }
        catch (DocumentStorageException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new DocumentStorageException(exception);
        }
    }

    public async Task<StoredDocumentReadResult> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        ValidateStorageKey(storageKey);
        CloudinaryReadResponse? response = null;
        try
        {
            response = await client.OpenReadAsync(storageKey, cancellationToken);
            if (string.IsNullOrWhiteSpace(response.ContentType) ||
                !response.Content.CanRead)
            {
                throw new InvalidOperationException(
                    "Cloud storage returned incomplete document metadata.");
            }

            return new StoredDocumentReadResult(
                response.Content,
                response.ContentType,
                response.SizeBytes,
                response.DisposeAsync);
        }
        catch (CloudinaryAssetNotFoundException)
        {
            if (response is not null) await response.DisposeAsync();
            throw new DocumentNotFoundException();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (response is not null) await response.DisposeAsync();
            throw;
        }
        catch (Exception exception)
        {
            if (response is not null) await response.DisposeAsync();
            throw new DocumentStorageException(exception);
        }
    }

    public async Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default) =>
        _ = await DeleteWithOutcomeAsync(storageKey, cancellationToken);

    public async Task<bool> DeleteWithOutcomeAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        ValidateStorageKey(storageKey);
        try
        {
            var response = await client.DeleteAsync(
                new CloudinaryDeleteRequest(storageKey),
                cancellationToken);
            if (!string.Equals(response.Result, "ok", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(response.Result, "not found", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Cloud storage returned an unexpected deletion result.");
            }
            return string.Equals(
                response.Result, "not found", StringComparison.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new DocumentStorageException(exception);
        }
    }

    private static void ValidateUploadResponse(
        CloudinaryUploadResponse response,
        string storageKey,
        string contentType,
        long expectedSize)
    {
        var expectedFormat = contentType switch
        {
            "image/jpeg" => new[] { "jpg", "jpeg" },
            "image/png" => ["png"],
            _ => []
        };

        if (!string.IsNullOrWhiteSpace(response.Error) ||
            !string.Equals(response.PublicId, storageKey, StringComparison.Ordinal) ||
            !string.Equals(response.ResourceType, "image", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(response.DeliveryType, "authenticated", StringComparison.OrdinalIgnoreCase) ||
            response.Bytes != expectedSize ||
            string.IsNullOrWhiteSpace(response.AssetId) ||
            string.IsNullOrWhiteSpace(response.Format) ||
            !expectedFormat.Contains(
                response.Format,
                StringComparer.OrdinalIgnoreCase))
        {
            throw new DocumentStorageException();
        }
    }

    private async Task TryDeleteUncertainUploadAsync(string storageKey)
    {
        try
        {
            await client.DeleteAsync(
                new CloudinaryDeleteRequest(storageKey),
                CancellationToken.None);
        }
        catch
        {
            // Preserve cancellation. Cleanup is best effort and provider details
            // must not escape this boundary.
        }
    }

    private static void ValidateStorageKey(string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        if (storageKey.StartsWith('/') ||
            storageKey.StartsWith('\\') ||
            storageKey.Contains("..", StringComparison.Ordinal) ||
            storageKey.Contains('\\'))
        {
            throw new ArgumentException("The storage key is invalid.", nameof(storageKey));
        }
    }
}
