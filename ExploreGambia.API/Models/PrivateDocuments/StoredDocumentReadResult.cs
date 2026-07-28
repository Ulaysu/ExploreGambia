namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Owns a readable private-document stream and all resources required to
/// support that stream.
/// </summary>
/// <remarks>
/// Callers must dispose this result asynchronously rather than disposing only
/// <see cref="Content"/>, so provider transport resources are also released.
/// Disposal is safe to invoke more than once and concurrently.
/// </remarks>
public sealed class StoredDocumentReadResult : IAsyncDisposable
{
    private readonly object disposalLock = new();
    private readonly Func<ValueTask>? disposeResourceAsync;
    private Task? disposalTask;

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
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes ?? 0);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "The document content stream must be readable.",
                nameof(content));
        }

        Content = content;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        this.disposeResourceAsync = disposeResourceAsync;
    }

    public Stream Content { get; }

    public string ContentType { get; }

    public long? SizeBytes { get; }

    public ValueTask DisposeAsync()
    {
        lock (disposalLock)
        {
            disposalTask ??= DisposeCoreAsync();
            return new ValueTask(disposalTask);
        }
    }

    private async Task DisposeCoreAsync()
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
