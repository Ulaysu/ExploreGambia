namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Describes a privately stored document without exposing provider-specific
/// identifiers, responses, or URLs.
/// </summary>
public sealed record StoredDocumentResult
{
    public StoredDocumentResult(
        string storageKey,
        string contentType,
        long sizeBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);

        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
    }

    /// <summary>
    /// Gets the opaque, server-generated identifier owned by the storage
    /// implementation.
    /// </summary>
    /// <remarks>
    /// Application code must preserve this value unchanged and must not parse
    /// it, generate it, treat it as a filesystem path, or use it to construct
    /// provider URLs.
    /// </remarks>
    public string StorageKey { get; }

    /// <summary>
    /// Gets the validated document media type.
    /// </summary>
    public string ContentType { get; }

    /// <summary>
    /// Gets the stored document size in bytes.
    /// </summary>
    public long SizeBytes { get; }
}
