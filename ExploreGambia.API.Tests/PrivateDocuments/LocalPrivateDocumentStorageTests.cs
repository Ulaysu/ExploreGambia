using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class LocalPrivateDocumentStorageTests : IDisposable
{
    private static readonly byte[] JpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private readonly string rootPath = Path.Combine(
        Path.GetTempPath(),
        "exploregambia-private-document-tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task UploadAndOpenReadAsync_RoundTripsContentAndMetadata()
    {
        var storage = CreateStorage();
        await using var upload = new MemoryStream(JpegBytes);

        var stored = await storage.UploadAsync(
            upload,
            "alice-passport.jpg",
            "image/jpeg");
        await using var read = await storage.OpenReadAsync(stored.StorageKey);
        using var copy = new MemoryStream();
        await read.Content.CopyToAsync(copy);

        Assert.Equal(JpegBytes, copy.ToArray());
        Assert.Equal("image/jpeg", stored.ContentType);
        Assert.Equal("image/jpeg", read.ContentType);
        Assert.Equal(JpegBytes.Length, stored.SizeBytes);
        Assert.Equal(JpegBytes.Length, read.SizeBytes);
        Assert.DoesNotContain(
            "alice-passport",
            stored.StorageKey,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DeleteAsync_RemovesDocumentAndIsIdempotent()
    {
        var storage = CreateStorage();
        await using var upload = new MemoryStream(JpegBytes);
        var stored = await storage.UploadAsync(
            upload,
            "passport.jpg",
            "image/jpeg");

        await storage.DeleteAsync(stored.StorageKey);
        await storage.DeleteAsync(stored.StorageKey);

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => storage.OpenReadAsync(stored.StorageKey));
    }

    [Fact]
    public async Task UploadAsync_WhenWriteIsCancelled_LeavesNoFiles()
    {
        var storage = CreateStorage();
        await using var upload = new CancelOnReplayStream(JpegBytes);
        using var cancellation = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.UploadAsync(
                upload,
                "passport.jpg",
                "image/jpeg",
                cancellation.Token));

        var remainingFiles = Directory.Exists(rootPath)
            ? Directory.EnumerateFiles(
                rootPath,
                "*",
                SearchOption.AllDirectories)
            : [];
        Assert.Empty(remainingFiles);
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("provider-verification/../../outside")]
    [InlineData("/absolute/document")]
    [InlineData(@"C:\outside\document")]
    [InlineData(@"provider-verification\2026\document")]
    [InlineData("provider-verification//document")]
    [InlineData("provider-verification/./document")]
    public async Task StorageOperations_WithUnsafeKey_RejectPath(
        string storageKey)
    {
        var storage = CreateStorage();

        await Assert.ThrowsAsync<DocumentValidationException>(
            () => storage.OpenReadAsync(storageKey));
        await Assert.ThrowsAsync<DocumentValidationException>(
            () => storage.DeleteAsync(storageKey));
    }

    [Fact]
    public async Task UploadAsync_InParallel_UsesIndependentUniqueKeys()
    {
        var storage = CreateStorage();
        var uploadTasks = Enumerable.Range(0, 100)
            .Select(async index =>
            {
                await using var upload = new MemoryStream(JpegBytes);
                return await storage.UploadAsync(
                    upload,
                    $"passport-{index}.jpg",
                    "image/jpeg");
            });

        var results = await Task.WhenAll(uploadTasks);
        var uniqueKeys = results
            .Select(result => result.StorageKey)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(results.Length, uniqueKeys.Count);
        Assert.All(
            results,
            result => Assert.Equal(JpegBytes.Length, result.SizeBytes));
    }

    public void Dispose()
    {
        if (Directory.Exists(rootPath))
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    private LocalPrivateDocumentStorage CreateStorage(
        IPrivateDocumentStorageKeyGenerator? keyGenerator = null)
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                MaxFileSizeBytes = 1_024,
                AllowedContentTypes = ["image/jpeg", "image/png"],
                AllowedExtensions = [".jpg", ".jpeg", ".png"],
                StoragePrefix = "provider-verification",
                Provider = PrivateDocumentStorageProvider.Local,
                LocalStorageRoot = rootPath
            });
        var fileNameValidator =
            new PrivateDocumentFileNameValidator(options);
        var documentValidator =
            new PrivateDocumentValidator(fileNameValidator, options);
        keyGenerator ??=
            new PrivateDocumentStorageKeyGenerator(options);

        return new LocalPrivateDocumentStorage(
            documentValidator,
            keyGenerator,
            options);
    }

    private sealed class CancelOnReplayStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream inner = new(bytes);
        private bool replay;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position
        {
            get => inner.Position;
            set
            {
                replay |= value == 0 && inner.Position > 0;
                inner.Position = value;
            }
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (replay)
            {
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
            }

            return await inner.ReadAsync(buffer, cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) =>
            inner.Seek(offset, origin);
        public override void Flush() => throw new NotSupportedException();
        public override void SetLength(long value) =>
            throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
