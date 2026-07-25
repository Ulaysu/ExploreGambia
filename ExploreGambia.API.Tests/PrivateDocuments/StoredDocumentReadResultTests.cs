using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class StoredDocumentReadResultTests
{
    [Fact]
    public void Constructor_WithValidMetadata_CreatesResult()
    {
        var content = new MemoryStream([1, 2, 3]);

        var result = new StoredDocumentReadResult(
            content,
            "image/png",
            content.Length);

        Assert.Same(content, result.Content);
        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(content.Length, result.SizeBytes);
    }

    [Fact]
    public void Constructor_WithNullContent_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new StoredDocumentReadResult(null!, "image/png"));
    }

    [Fact]
    public void Constructor_WithUnreadableContent_Throws()
    {
        var content = new UnreadableStream();

        Assert.Throws<ArgumentException>(
            () => new StoredDocumentReadResult(content, "image/png"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithInvalidContentType_Throws(string? contentType)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => new StoredDocumentReadResult(
                new MemoryStream([1]),
                contentType!));
    }

    [Fact]
    public void Constructor_WithNegativeSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new StoredDocumentReadResult(
                new MemoryStream([1]),
                "image/png",
                -1));
    }

    [Fact]
    public async Task DisposeAsync_DisposesContentAndProviderResourceOnce()
    {
        var content = new RecordingStream();
        var providerDisposalCount = 0;
        var result = new StoredDocumentReadResult(
            content,
            "image/png",
            sizeBytes: null,
            () =>
            {
                providerDisposalCount++;
                return ValueTask.CompletedTask;
            });

        await Task.WhenAll(
            result.DisposeAsync().AsTask(),
            result.DisposeAsync().AsTask());

        Assert.Equal(1, content.DisposeCount);
        Assert.Equal(1, providerDisposalCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenContentDisposalFails_StillDisposesProviderResource()
    {
        var providerDisposed = false;
        var result = new StoredDocumentReadResult(
            new ThrowingDisposeStream(),
            "image/png",
            sizeBytes: null,
            () =>
            {
                providerDisposed = true;
                return ValueTask.CompletedTask;
            });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => result.DisposeAsync().AsTask());

        Assert.True(providerDisposed);
    }

    private sealed class RecordingStream : MemoryStream
    {
        public int DisposeCount { get; private set; }

        public override ValueTask DisposeAsync()
        {
            DisposeCount++;
            return base.DisposeAsync();
        }
    }

    private sealed class ThrowingDisposeStream : MemoryStream
    {
        public override ValueTask DisposeAsync()
        {
            return ValueTask.FromException(
                new InvalidOperationException("Content disposal failed."));
        }
    }

    private sealed class UnreadableStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) =>
            throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
