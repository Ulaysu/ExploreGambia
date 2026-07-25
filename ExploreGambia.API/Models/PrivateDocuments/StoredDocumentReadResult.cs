namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Owns a readable private-document stream and all resources required to
/// support that stream.
/// </summary>
public sealed class StoredDocumentReadResult : IAsyncDisposable
{
    private readonly Func<ValueTask>? disposeResourceAsync;

    public StoredDocumentReadResult(
        Stream content,
        string contentType,
        long? sizeBytes = null)
        : this(content, contentType, sizeBytes, disposeResourceAsync: null)
    {
    }

    internal StoredDocumentReadResult(
        Stream content,
        string contentType,
        long? sizeBytes,
        Func<ValueTask>? disposeResourceAsync)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        Content = content;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        this.disposeResourceAsync = disposeResourceAsync;
    }

    public Stream Content { get; }

    public string ContentType { get; }

    public long? SizeBytes { get; }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await Content.DisposeAsync();
        }
        finally
        {
            if (disposeResourceAsync is not null)
            {
                await disposeResourceAsync();
            }
        }
    }
}
