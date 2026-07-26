using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class CloudinaryPrivateDocumentStorageTests
{
    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private const string Key =
        "provider-verification/2026/07/0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Upload_ConstructsAuthenticatedImageRequestWithoutTransformations()
    {
        var client = new FakeClient();
        var storage = CreateStorage(client);
        await using var content = new MemoryStream(Jpeg);

        var result = await storage.UploadAsync(
            content, "passport.jpg", "image/jpeg");

        var request = Assert.IsType<CloudinaryUploadRequest>(client.UploadRequest);
        Assert.Equal(Key, request.PublicId);
        Assert.Equal("image", request.ResourceType);
        Assert.Equal("authenticated", request.DeliveryType);
        Assert.False(request.ApplyTransformations);
        Assert.Equal(Key, result.StorageKey);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(Jpeg.Length, result.SizeBytes);
    }

    [Theory]
    [InlineData("wrong", "image", "authenticated", 8, null)]
    [InlineData(Key, "raw", "authenticated", 8, null)]
    [InlineData(Key, "image", "upload", 8, null)]
    [InlineData(Key, "image", "authenticated", 7, null)]
    [InlineData(Key, "image", "authenticated", 8, "provider error")]
    public async Task Upload_RejectsMalformedOrContradictoryResponse(
        string publicId,
        string resourceType,
        string deliveryType,
        long bytes,
        string? error)
    {
        var client = new FakeClient
        {
            UploadResponse = new(
                publicId, resourceType, deliveryType, bytes, "jpg", error,
                "http://public", "https://signed", "asset-id")
        };
        var storage = CreateStorage(client);
        await using var content = new MemoryStream(Jpeg);

        var exception = await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.UploadAsync(
                content, "passport.jpg", "image/jpeg"));

        Assert.Equal(DocumentStorageException.SafeMessage, exception.Message);
        Assert.DoesNotContain("provider", exception.Message);
        Assert.Equal(Key, client.DeleteRequest?.PublicId);
        Assert.Equal(CancellationToken.None, client.DeleteCancellationToken);
    }

    [Theory]
    [InlineData(null, "asset-id")]
    [InlineData("", "asset-id")]
    [InlineData("png", "asset-id")]
    [InlineData("jpg", null)]
    [InlineData("jpg", "")]
    public async Task Upload_RejectsMissingOrContradictoryFormatAndAssetIdentity(
        string? format,
        string? assetId)
    {
        var client = new FakeClient
        {
            UploadResponse = new(
                Key, "image", "authenticated", Jpeg.Length, format, null,
                "http://public", "https://signed", assetId)
        };
        var storage = CreateStorage(client);
        await using var content = new MemoryStream(Jpeg);

        await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.UploadAsync(
                content, "passport.jpg", "image/jpeg"));

        Assert.Equal(Key, client.DeleteRequest?.PublicId);
    }

    [Fact]
    public async Task Upload_WhenProviderFails_TranslatesFailure()
    {
        var client = new FakeClient
        {
            UploadException = new InvalidOperationException(
                "api_secret=https://private.example")
        };
        var storage = CreateStorage(client);
        await using var content = new MemoryStream(Jpeg);

        var exception = await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.UploadAsync(
                content, "passport.jpg", "image/jpeg"));

        Assert.Equal(DocumentStorageException.SafeMessage, exception.Message);
    }

    [Fact]
    public async Task Upload_WhenCancellationRacesWithCreation_AttemptsCleanup()
    {
        using var cancellation = new CancellationTokenSource();
        var client = new FakeClient
        {
            AfterUpload = cancellation.Cancel
        };
        var storage = CreateStorage(client);
        await using var content = new MemoryStream(Jpeg);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.UploadAsync(
                content, "passport.jpg", "image/jpeg", cancellation.Token));

        Assert.Equal(Key, client.DeleteRequest?.PublicId);
        Assert.Equal(CancellationToken.None, client.DeleteCancellationToken);
    }

    [Fact]
    public async Task OpenRead_StreamsMetadataAndDisposesProviderResource()
    {
        var disposed = false;
        var client = new FakeClient
        {
            ReadResponse = new(
                new MemoryStream(Jpeg),
                "image/jpeg",
                Jpeg.Length,
                () =>
                {
                    disposed = true;
                    return ValueTask.CompletedTask;
                })
        };
        var storage = CreateStorage(client);

        await using (var result = await storage.OpenReadAsync(Key))
        {
            Assert.Same(client.ReadResponse.Content, result.Content);
            Assert.Equal("image/jpeg", result.ContentType);
            Assert.Equal(Jpeg.Length, result.SizeBytes);
            Assert.False(disposed);
        }

        Assert.True(disposed);
    }

    [Fact]
    public async Task OpenRead_WhenMissing_TranslatesWithoutProviderDetails()
    {
        var storage = CreateStorage(new FakeClient
        {
            ReadException = new CloudinaryAssetNotFoundException()
        });

        var exception = await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => storage.OpenReadAsync(Key));

        Assert.DoesNotContain("Cloudinary", exception.Message);
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("not found")]
    public async Task Delete_IsAuthenticatedInvalidatingAndIdempotent(
        string providerResult)
    {
        var client = new FakeClient
        {
            DeleteResponse = new(providerResult)
        };
        var storage = CreateStorage(client);

        await storage.DeleteAsync(Key);

        Assert.Equal(Key, client.DeleteRequest?.PublicId);
        Assert.Equal("image", client.DeleteRequest?.ResourceType);
        Assert.Equal("authenticated", client.DeleteRequest?.DeliveryType);
        Assert.True(client.DeleteRequest?.Invalidate);
    }

    [Fact]
    public async Task Delete_WhenProviderFails_UsesSafeStorageException()
    {
        var storage = CreateStorage(new FakeClient
        {
            DeleteException = new Exception("signed-url=https://secret")
        });

        var exception = await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.DeleteAsync(Key));

        Assert.Equal(DocumentStorageException.SafeMessage, exception.Message);
    }

    [Fact]
    public void ApplicationFacingResults_DoNotExposeCloudinaryUrlsOrIdentifiers()
    {
        var publicProperties = new[]
        {
            typeof(ExploreGambia.API.Models.PrivateDocuments.StoredDocumentResult),
            typeof(ExploreGambia.API.Models.PrivateDocuments.StoredDocumentReadResult)
        }.SelectMany(type => type.GetProperties())
         .Select(property => property.Name)
         .ToArray();

        Assert.DoesNotContain(publicProperties, name =>
            name.Contains("Url", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Asset", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Cloudinary", StringComparison.OrdinalIgnoreCase));
    }

    private static CloudinaryPrivateDocumentStorage CreateStorage(
        FakeClient client)
    {
        var options = Options.Create(new PrivateDocumentStorageOptions
        {
            MaxFileSizeBytes = 1024,
            AllowedContentTypes = ["image/jpeg", "image/png"],
            AllowedExtensions = [".jpg", ".jpeg", ".png"],
            StoragePrefix = "provider-verification",
            Provider = ExploreGambia.API.Models.PrivateDocuments.PrivateDocumentStorageProvider.Cloudinary
        });
        var fileNames = new PrivateDocumentFileNameValidator(options);
        var validator = new PrivateDocumentValidator(fileNames, options);
        return new CloudinaryPrivateDocumentStorage(
            validator, new FixedKeyGenerator(), client);
    }

    private sealed class FixedKeyGenerator : IPrivateDocumentStorageKeyGenerator
    {
        public string GenerateKey() => Key;
    }

    private sealed class FakeClient : ICloudinaryPrivateDocumentClient
    {
        public CloudinaryUploadRequest? UploadRequest { get; private set; }
        public CloudinaryDeleteRequest? DeleteRequest { get; private set; }
        public CancellationToken DeleteCancellationToken { get; private set; }
        public Action? AfterUpload { get; init; }
        public Exception? UploadException { get; init; }
        public Exception? ReadException { get; init; }
        public Exception? DeleteException { get; init; }
        public CloudinaryUploadResponse UploadResponse { get; init; } =
            new(Key, "image", "authenticated", Jpeg.Length, "jpg", null,
                "http://public", "https://signed", "asset-id");
        public CloudinaryReadResponse ReadResponse { get; init; } =
            new(new MemoryStream(Jpeg), "image/jpeg", Jpeg.Length,
                () => ValueTask.CompletedTask);
        public CloudinaryDeleteResponse DeleteResponse { get; init; } =
            new("ok");

        public Task<CloudinaryUploadResponse> UploadAsync(
            CloudinaryUploadRequest request,
            CancellationToken cancellationToken)
        {
            UploadRequest = request;
            if (UploadException is not null) throw UploadException;
            AfterUpload?.Invoke();
            return Task.FromResult(UploadResponse);
        }

        public Task<CloudinaryReadResponse> OpenReadAsync(
            string publicId,
            CancellationToken cancellationToken)
        {
            if (ReadException is not null) throw ReadException;
            return Task.FromResult(ReadResponse);
        }

        public Task<CloudinaryDeleteResponse> DeleteAsync(
            CloudinaryDeleteRequest request,
            CancellationToken cancellationToken)
        {
            DeleteRequest = request;
            DeleteCancellationToken = cancellationToken;
            if (DeleteException is not null) throw DeleteException;
            return Task.FromResult(DeleteResponse);
        }
    }
}
