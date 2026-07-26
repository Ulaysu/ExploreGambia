namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Carries validated private-document content to a storage provider.
/// </summary>
/// <remarks>
/// The content stream begins at the first byte of the validated document.
/// Disposing this result releases validator-owned replay resources but never
/// disposes the caller-owned upload stream.
/// </remarks>
public sealed class ValidatedPrivateDocument : IAsyncDisposable
{
    private readonly bool ownsContent;
    private int disposed;

    internal ValidatedPrivateDocument(
        Stream content,
        string contentType,
        long sizeBytes,
        bool ownsContent)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "Validated document content must be readable.",
                nameof(content));
        }

        Content = content;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        this.ownsContent = ownsContent;
    }

    public Stream Content { get; }

    public string ContentType { get; }

    public long SizeBytes { get; }

    public ValueTask DisposeAsync()
    {
        if (!ownsContent ||
            Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        return Content.DisposeAsync();
    }
}
