using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class CloudinaryPrivateDocumentResilienceTests
{
    [Fact]
    public async Task Read_RetriesTransientFailuresWithinBound()
    {
        var transport = new RecordingTransport
        {
            ReadFailuresRemaining = 2
        };
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await client.OpenReadAsync("key", CancellationToken.None);

        Assert.Equal(3, transport.ReadAttempts);
    }

    [Fact]
    public async Task Read_StopsAfterBoundedAttempts()
    {
        var transport = new RecordingTransport
        {
            ReadFailuresRemaining = 10
        };
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.OpenReadAsync("key", CancellationToken.None));

        Assert.Equal(3, transport.ReadAttempts);
    }

    [Fact]
    public async Task RetryDelay_HonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var transport = new RecordingTransport
        {
            ReadFailuresRemaining = 10,
            OnRead = cancellation.Cancel
        };
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.OpenReadAsync("key", cancellation.Token));

        Assert.Equal(1, transport.ReadAttempts);
    }

    [Fact]
    public async Task Delete_RetriesBecauseOperationIsIdempotent()
    {
        var transport = new RecordingTransport
        {
            DeleteFailuresRemaining = 2
        };
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await client.DeleteAsync(
            new CloudinaryDeleteRequest("key"),
            CancellationToken.None);

        Assert.Equal(3, transport.DeleteAttempts);
    }

    [Fact]
    public async Task Upload_IsNeverRetriedAndUncertainAssetIsCleanedUp()
    {
        var transport = new RecordingTransport
        {
            UploadException = new HttpRequestException("response lost")
        };
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.UploadAsync(
                new CloudinaryUploadRequest(
                    new MemoryStream([1]), "key", "image/jpeg"),
                CancellationToken.None));

        Assert.Equal(1, transport.UploadAttempts);
        Assert.Equal(1, transport.DeleteAttempts);
        Assert.Equal("key", transport.LastDeleteRequest?.PublicId);
    }

    [Fact]
    public async Task ConcurrentDeletesRemainIndependentAndDeterministic()
    {
        var transport = new RecordingTransport();
        var client = new ResilientCloudinaryPrivateDocumentClient(transport);

        await Task.WhenAll(
            Enumerable.Range(0, 50).Select(_ =>
                client.DeleteAsync(
                    new CloudinaryDeleteRequest("same-key"),
                    CancellationToken.None)));

        Assert.Equal(50, transport.DeleteAttempts);
    }

    private sealed class RecordingTransport
        : ICloudinaryPrivateDocumentTransport
    {
        private int readAttempts;
        private int deleteAttempts;
        private int uploadAttempts;
        public int ReadFailuresRemaining;
        public int DeleteFailuresRemaining;
        public Action? OnRead { get; init; }
        public Exception? UploadException { get; init; }
        public int ReadAttempts => readAttempts;
        public int DeleteAttempts => deleteAttempts;
        public int UploadAttempts => uploadAttempts;
        public CloudinaryDeleteRequest? LastDeleteRequest { get; private set; }

        public Task<CloudinaryUploadResponse> UploadAsync(
            CloudinaryUploadRequest request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref uploadAttempts);
            if (UploadException is not null) throw UploadException;
            return Task.FromResult(new CloudinaryUploadResponse(
                request.PublicId, "image", "authenticated", 1, "jpg",
                null, null, null, null));
        }

        public Task<CloudinaryReadResponse> OpenReadAsync(
            string publicId,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref readAttempts);
            OnRead?.Invoke();
            if (Interlocked.Decrement(ref ReadFailuresRemaining) >= 0)
            {
                throw new HttpRequestException("transient");
            }

            return Task.FromResult(new CloudinaryReadResponse(
                new MemoryStream([1]), "image/jpeg", 1,
                () => ValueTask.CompletedTask));
        }

        public Task<CloudinaryDeleteResponse> DeleteAsync(
            CloudinaryDeleteRequest request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref deleteAttempts);
            LastDeleteRequest = request;
            if (Interlocked.Decrement(ref DeleteFailuresRemaining) >= 0)
            {
                throw new HttpRequestException("transient");
            }

            return Task.FromResult(new CloudinaryDeleteResponse("ok"));
        }
    }
}
