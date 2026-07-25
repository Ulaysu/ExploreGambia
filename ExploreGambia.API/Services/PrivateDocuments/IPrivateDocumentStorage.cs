using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Services.PrivateDocuments;

/// <summary>
/// Provides provider-independent storage operations for private documents.
/// </summary>
/// <remarks>
/// Implementations must keep documents private and must not expose public,
/// signed, authenticated, or otherwise reusable provider URLs.
///
/// Storage keys are opaque implementation-owned identifiers. Callers must not
/// parse, generate, modify, or use them to construct provider URLs.
///
/// This abstraction provides backend access to document content but does not
/// perform authorization. Callers must authorize access before opening a
/// document for reading.
///
/// Implementations must not dispose streams supplied to <see cref="UploadAsync"/>.
/// Callers own those streams. Streams returned by <see cref="OpenReadAsync"/> are
/// owned by the caller and must be disposed through the returned read result.
/// </remarks>
public interface IPrivateDocumentStorage
{
    /// <summary>
    /// Validates and privately stores a document using a server-generated
    /// storage key.
    /// </summary>
    /// <remarks>
    /// The original filename is validation input only and must not determine
    /// the storage key or location. The implementation must not dispose
    /// <paramref name="content"/>.
    /// </remarks>
    Task<StoredDocumentResult> UploadAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a private document for authorized backend streaming.
    /// </summary>
    /// <remarks>
    /// The returned result owns its content stream and any associated provider
    /// resources. The caller must dispose the result asynchronously. This
    /// operation must never return a provider URL.
    /// </remarks>
    Task<StoredDocumentReadResult> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes a private document.
    /// </summary>
    /// <remarks>
    /// Deletion must be idempotent. Deleting an already missing document must
    /// be safe for callers to treat as success.
    /// </remarks>
    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}
