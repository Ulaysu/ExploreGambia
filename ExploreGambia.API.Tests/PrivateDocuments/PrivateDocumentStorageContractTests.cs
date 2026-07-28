using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public abstract class PrivateDocumentStorageContractTests
{
    protected static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];

    protected abstract IPrivateDocumentStorage CreateStorage();
    protected abstract int ProviderUploadCount { get; }

    [Fact]
    public async Task Upload_ReturnsOpaqueMetadataAndDoesNotOwnCallerStream()
    {
        var storage = CreateStorage();
        await using var content = new TrackingStream(Jpeg);

        var result = await storage.UploadAsync(
            content, "alice-passport.jpg", "image/jpeg");

        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(Jpeg.Length, result.SizeBytes);
        Assert.DoesNotContain(
            "alice", result.StorageKey, StringComparison.OrdinalIgnoreCase);
        Assert.False(content.WasDisposed);
    }

    [Fact]
    public async Task RejectedUpload_NeverInvokesProvider()
    {
        var storage = CreateStorage();
        await using var content = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes("%PDF-1.7"));
        var before = ProviderUploadCount;

        await Assert.ThrowsAsync<DocumentValidationException>(
            () => storage.UploadAsync(
                content, "document.pdf", "application/pdf"));

        Assert.Equal(before, ProviderUploadCount);
    }

    [Fact]
    public async Task Read_ReturnsCompleteReadableContentAndMetadata()
    {
        var storage = CreateStorage();
        await using var upload = new MemoryStream(Jpeg);
        var stored = await storage.UploadAsync(
            upload, "passport.jpg", "image/jpeg");

        await using var read = await storage.OpenReadAsync(stored.StorageKey);
        using var copy = new MemoryStream();
        await read.Content.CopyToAsync(copy);

        Assert.True(read.Content.CanRead);
        Assert.Equal(Jpeg, copy.ToArray());
        Assert.Equal(stored.ContentType, read.ContentType);
        Assert.Equal(stored.SizeBytes, read.SizeBytes);
    }

    [Fact]
    public async Task MissingRead_ThrowsPredictableException()
    {
        var storage = CreateStorage();

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => storage.OpenReadAsync(
                "provider-verification/2026/07/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
    }

    [Fact]
    public async Task Delete_MakesDocumentUnavailable()
    {
        var storage = CreateStorage();
        await using var upload = new MemoryStream(Jpeg);
        var stored = await storage.UploadAsync(
            upload, "passport.jpg", "image/jpeg");

        await storage.DeleteAsync(stored.StorageKey);

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => storage.OpenReadAsync(stored.StorageKey));
    }

    [Fact]
    public async Task RepeatedDelete_IsIdempotent()
    {
        var storage = CreateStorage();
        await using var upload = new MemoryStream(Jpeg);
        var stored = await storage.UploadAsync(
            upload, "passport.jpg", "image/jpeg");

        await storage.DeleteAsync(stored.StorageKey);
        await storage.DeleteAsync(stored.StorageKey);
    }

    [Theory]
    [InlineData("upload")]
    [InlineData("read")]
    [InlineData("delete")]
    public async Task Operations_HonorPreCancelledToken(string operation)
    {
        var storage = CreateStorage();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () =>
            {
                switch (operation)
                {
                    case "upload":
                        await using (var content = new MemoryStream(Jpeg))
                        {
                            await storage.UploadAsync(
                                content, "passport.jpg", "image/jpeg",
                                cancellation.Token);
                        }
                        break;
                    case "read":
                        await storage.OpenReadAsync(
                            "provider-verification/2026/07/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                            cancellation.Token);
                        break;
                    default:
                        await storage.DeleteAsync(
                            "provider-verification/2026/07/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                            cancellation.Token);
                        break;
                }
            });
    }

    private sealed class TrackingStream(byte[] content)
        : MemoryStream(content)
    {
        public bool WasDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}

public sealed class LocalPrivateDocumentStorageContractTests
    : PrivateDocumentStorageContractTests, IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "eg-contract-local", Guid.NewGuid().ToString("N"));

    protected override int ProviderUploadCount =>
        Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.document",
                SearchOption.AllDirectories).Count()
            : 0;

    protected override IPrivateDocumentStorage CreateStorage()
    {
        var options = CreateOptions(
            PrivateDocumentStorageProvider.Local, root);
        return new LocalPrivateDocumentStorage(
            CreateValidator(options),
            new PrivateDocumentStorageKeyGenerator(options),
            options);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    internal static IOptions<PrivateDocumentStorageOptions> CreateOptions(
        PrivateDocumentStorageProvider provider,
        string? root = null) =>
        Options.Create(new PrivateDocumentStorageOptions
        {
            MaxFileSizeBytes = 1024,
            AllowedContentTypes = ["image/jpeg", "image/png"],
            AllowedExtensions = [".jpg", ".jpeg", ".png"],
            StoragePrefix = "provider-verification",
            Provider = provider,
            LocalStorageRoot = root
        });

    internal static IPrivateDocumentValidator CreateValidator(
        IOptions<PrivateDocumentStorageOptions> options) =>
        new PrivateDocumentValidator(
            new PrivateDocumentFileNameValidator(options),
            options);
}

public sealed class FakeCloudinaryPrivateDocumentStorageContractTests
    : PrivateDocumentStorageContractTests
{
    private readonly InMemoryCloudinaryClient client = new();

    protected override int ProviderUploadCount => client.UploadCount;

    protected override IPrivateDocumentStorage CreateStorage()
    {
        var options =
            LocalPrivateDocumentStorageContractTests.CreateOptions(
                PrivateDocumentStorageProvider.Cloudinary);
        return new CloudinaryPrivateDocumentStorage(
            LocalPrivateDocumentStorageContractTests.CreateValidator(options),
            new PrivateDocumentStorageKeyGenerator(options),
            client);
    }

    private sealed class InMemoryCloudinaryClient
        : ICloudinaryPrivateDocumentClient
    {
        private readonly ConcurrentDictionary<
            string, (byte[] Bytes, string ContentType)> documents = new();
        private int uploadCount;
        public int UploadCount => uploadCount;

        public async Task<CloudinaryUploadResponse> UploadAsync(
            CloudinaryUploadRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var buffer = new MemoryStream();
            await request.Content.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            documents[request.PublicId] = (bytes, request.ContentType);
            Interlocked.Increment(ref uploadCount);
            return new CloudinaryUploadResponse(
                request.PublicId, "image", "authenticated", bytes.Length,
                request.ContentType == "image/png" ? "png" : "jpg",
                null, null, null, "fake-asset-id");
        }

        public Task<CloudinaryReadResponse> OpenReadAsync(
            string publicId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!documents.TryGetValue(publicId, out var document))
            {
                throw new CloudinaryAssetNotFoundException();
            }

            return Task.FromResult(new CloudinaryReadResponse(
                new MemoryStream(document.Bytes, writable: false),
                document.ContentType,
                document.Bytes.Length,
                () => ValueTask.CompletedTask));
        }

        public Task<CloudinaryDeleteResponse> DeleteAsync(
            CloudinaryDeleteRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var removed = documents.TryRemove(request.PublicId, out _);
            return Task.FromResult(
                new CloudinaryDeleteResponse(removed ? "ok" : "not found"));
        }
    }
}
