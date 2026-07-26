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
}
