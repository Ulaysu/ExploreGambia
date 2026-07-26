using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Validation;

namespace ExploreGambia.API.Services.PrivateDocuments;

/// <summary>
/// Enforces provider-independent validation before delegating storage work.
/// </summary>
public sealed class ValidatingPrivateDocumentStorage(
    IPrivateDocumentValidator validator,
    IPrivateDocumentStorage provider) : IPrivateDocumentStorage
{
    public async Task<StoredDocumentResult> UploadAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await using var validated = await validator.ValidateAsync(
            content,
            originalFileName,
            contentType,
            cancellationToken);

        return await provider.UploadAsync(
            validated.Content,
            originalFileName,
            validated.ContentType,
            cancellationToken);
    }

    public Task<StoredDocumentReadResult> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default) =>
        provider.OpenReadAsync(storageKey, cancellationToken);

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default) =>
        provider.DeleteAsync(storageKey, cancellationToken);
}
