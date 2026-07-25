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
    /// <paramref name="content"/> on success, failure, or cancellation. The
    /// caller remains responsible for disposing it.
    /// </remarks>
    /// <param name="content">
    /// A readable caller-owned stream. Implementations may consume the stream
    /// but must preserve all bytes inspected during validation for upload.
    /// </param>
    /// <param name="originalFileName">
    /// The client-supplied filename used only for validation.
    /// </param>
    /// <param name="contentType">
    /// The client-declared media type used as validation input.
    /// </param>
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
    /// <param name="storageKey">
    /// An opaque identifier previously returned by <see cref="UploadAsync"/>.
    /// Callers must pass it through unchanged and must not parse it, generate
    /// it, treat it as a path, or derive a provider URL from it.
    /// </param>
    /// <returns>
    /// A result that exclusively owns its content stream and associated
    /// provider resources. Ownership transfers to the caller only after this
    /// operation completes successfully. Implementations must clean up any
    /// resources acquired by a failed or cancelled read.
    /// </returns>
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
    /// <param name="storageKey">
    /// An opaque identifier previously returned by <see cref="UploadAsync"/>.
    /// Callers must pass it through unchanged and must not parse it, generate
    /// it, treat it as a path, or derive a provider URL from it.
    /// </param>
    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}
