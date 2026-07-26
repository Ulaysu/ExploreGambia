using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Net;

namespace ExploreGambia.API.Tests.PrivateDocuments;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CloudinaryPrivateIntegrationCollection
{
    public const string Name = "Cloudinary private integration";
}

[Collection(CloudinaryPrivateIntegrationCollection.Name)]
[Trait("Category", "CloudinaryIntegration")]
public sealed class CloudinaryPrivateDocumentIntegrationTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [CloudinaryIntegrationFact]
    public async Task Upload_UsesAuthenticatedImageDelivery()
    {
        await using var fixture = new CloudinaryFixture();

        var (stored, response) = await fixture.UploadAsync(Png);

        Assert.Equal(stored.StorageKey, response.PublicId);
        Assert.Equal("image", response.ResourceType, ignoreCase: true);
        Assert.Equal("authenticated", response.DeliveryType, ignoreCase: true);
    }

    [CloudinaryIntegrationFact]
    public async Task UploadAndRead_RoundTripsBytesAndContentType()
    {
        await using var fixture = new CloudinaryFixture();
        var (stored, _) = await fixture.UploadAsync(Png);

        await using var read = await fixture.Storage.OpenReadAsync(
            stored.StorageKey);
        using var copy = new MemoryStream();
        await read.Content.CopyToAsync(copy);

        Assert.Equal(Png, copy.ToArray());
        Assert.Equal("image/png", read.ContentType);
        Assert.Equal(Png.Length, read.SizeBytes);
    }

    [CloudinaryIntegrationFact]
    public async Task Delete_RemovesAssetAndFutureReadsFail()
    {
        await using var fixture = new CloudinaryFixture();
        var (stored, _) = await fixture.UploadAsync(Png);

        await fixture.Storage.DeleteAsync(stored.StorageKey);

        await fixture.AssertEventuallyMissingAsync(stored.StorageKey);
    }

    [CloudinaryIntegrationFact]
    public async Task RepeatedDelete_RemainsIdempotent()
    {
        await using var fixture = new CloudinaryFixture();
        var (stored, _) = await fixture.UploadAsync(Png);

        await fixture.Storage.DeleteAsync(stored.StorageKey);
        await fixture.Storage.DeleteAsync(stored.StorageKey);
    }

    [CloudinaryIntegrationFact]
    public async Task StorageKey_MapsExactlyToPublicId()
    {
        await using var fixture = new CloudinaryFixture();

        var (stored, response) = await fixture.UploadAsync(Png);

        Assert.Equal(stored.StorageKey, response.PublicId);
        Assert.StartsWith(fixture.Prefix + "/", stored.StorageKey);
    }

    [CloudinaryIntegrationFact]
    public async Task AuthenticatedAsset_IsDeniedByUnsignedPublicDelivery()
    {
        await using var fixture = new CloudinaryFixture();
        var (stored, _) = await fixture.UploadAsync(Png);

        using var response = await fixture.HttpClient.GetAsync(
            fixture.CreateUnsignedPublicUrl(stored.StorageKey));

        Assert.False(response.IsSuccessStatusCode);
        Assert.Contains(
            response.StatusCode,
            new[]
            {
                HttpStatusCode.NotFound,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Forbidden
            });
    }

    [CloudinaryIntegrationFact]
    public async Task MalformedProviderResponse_FailsSecurely()
    {
        await using var fixture = new CloudinaryFixture();
        var storage = fixture.CreateStorage(new MalformedClient());
        await using var content = new MemoryStream(Png);

        var exception = await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.UploadAsync(
                content, "test.png", "image/png"));

        Assert.Equal(DocumentStorageException.SafeMessage, exception.Message);
    }

    private sealed class CloudinaryFixture : IAsyncDisposable
    {
        private readonly ConcurrentBag<string> keys = [];
        private readonly CloudinaryPrivateDocumentClient transport;
        private readonly IPrivateDocumentStorageKeyGenerator keyGenerator;
        private readonly TrackingClient trackingClient;

        internal CloudinaryFixture()
        {
            CloudName = Required(
                "PRIVATE_DOCUMENT_CLOUDINARY_CLOUD_NAME");
            var cloudinaryOptions = Options.Create(
                new CloudinaryPrivateDocumentStorageOptions
                {
                    CloudName = CloudName,
                    ApiKey = Required(
                        "PRIVATE_DOCUMENT_CLOUDINARY_API_KEY"),
                    ApiSecret = Required(
                        "PRIVATE_DOCUMENT_CLOUDINARY_API_SECRET")
                });
            HttpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(30)
            };
            transport = new CloudinaryPrivateDocumentClient(
                cloudinaryOptions, HttpClient);
            Client = new ResilientCloudinaryPrivateDocumentClient(transport);
            trackingClient = new TrackingClient(Client);
            Prefix = $"integration-tests/{Guid.NewGuid():N}";
            var options = Options.Create(new PrivateDocumentStorageOptions
            {
                MaxFileSizeBytes = 5 * 1024 * 1024,
                AllowedContentTypes = ["image/jpeg", "image/png"],
                AllowedExtensions = [".jpg", ".jpeg", ".png"],
                StoragePrefix = Prefix,
                Provider = PrivateDocumentStorageProvider.Cloudinary
            });
            keyGenerator = new PrivateDocumentStorageKeyGenerator(options);
            Validator = new PrivateDocumentValidator(
                new PrivateDocumentFileNameValidator(options),
                options);
            Storage = CreateStorage(trackingClient);
        }

        internal string CloudName { get; }
        internal string Prefix { get; }
        internal HttpClient HttpClient { get; }
        internal ICloudinaryPrivateDocumentClient Client { get; }
        internal IPrivateDocumentValidator Validator { get; }
        internal CloudinaryPrivateDocumentStorage Storage { get; }

        internal CloudinaryPrivateDocumentStorage CreateStorage(
            ICloudinaryPrivateDocumentClient client) =>
            new(Validator, keyGenerator, client);

        internal async Task<(StoredDocumentResult Stored,
            CloudinaryUploadResponse Response)> UploadAsync(byte[] bytes)
        {
            await using var content = new MemoryStream(bytes);
            var stored = await Storage.UploadAsync(
                content, "integration-test.png", "image/png");
            keys.Add(stored.StorageKey);

            return (stored, trackingClient.LastUploadResponse
                ?? throw new InvalidOperationException(
                    "Cloudinary upload response was not captured."));
        }

        internal Uri CreateUnsignedPublicUrl(string storageKey)
        {
            var path = string.Join('/',
                storageKey.Split('/').Select(Uri.EscapeDataString));
            return new Uri(
                $"https://res.cloudinary.com/{Uri.EscapeDataString(CloudName)}/image/upload/{path}.png");
        }

        internal async Task AssertEventuallyMissingAsync(string key)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    await using var read = await Storage.OpenReadAsync(key);
                }
                catch (DocumentNotFoundException)
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            throw new Xunit.Sdk.XunitException(
                "Deleted Cloudinary asset remained readable.");
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await CloudinaryIntegrationAssetCleanup.DeleteAllAsync(
                    keys,
                    async key =>
                    {
                        await Client.DeleteAsync(
                        new CloudinaryDeleteRequest(key),
                        CancellationToken.None);
                    });
            }
            finally
            {
                HttpClient.Dispose();
            }
        }

        private static string Required(string variable) =>
            Environment.GetEnvironmentVariable(variable)
            ?? throw new InvalidOperationException(
                $"Missing integration-test variable {variable}.");

        private sealed class TrackingClient(
            ICloudinaryPrivateDocumentClient inner)
            : ICloudinaryPrivateDocumentClient
        {
            internal CloudinaryUploadResponse? LastUploadResponse { get; private set; }

            public async Task<CloudinaryUploadResponse> UploadAsync(
                CloudinaryUploadRequest request,
                CancellationToken cancellationToken)
            {
                LastUploadResponse = await inner.UploadAsync(
                    request, cancellationToken);
                return LastUploadResponse;
            }

            public Task<CloudinaryReadResponse> OpenReadAsync(
                string publicId,
                CancellationToken cancellationToken) =>
                inner.OpenReadAsync(publicId, cancellationToken);

            public Task<CloudinaryDeleteResponse> DeleteAsync(
                CloudinaryDeleteRequest request,
                CancellationToken cancellationToken) =>
                inner.DeleteAsync(request, cancellationToken);
        }
    }

    private sealed class MalformedClient : ICloudinaryPrivateDocumentClient
    {
        public Task<CloudinaryUploadResponse> UploadAsync(
            CloudinaryUploadRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CloudinaryUploadResponse(
                "wrong-key", "raw", "upload", 0, null,
                "unexpected response", "http://public",
                "https://signed", "asset-id"));

        public Task<CloudinaryReadResponse> OpenReadAsync(
            string publicId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<CloudinaryDeleteResponse> DeleteAsync(
            CloudinaryDeleteRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CloudinaryDeleteResponse("not found"));
    }
}

public sealed class CloudinaryIntegrationAssetCleanupTests
{
    [Fact]
    public async Task Cleanup_AttemptsEveryAssetAndRedactsProviderFailures()
    {
        var attempted = new List<string>();

        var exception = await Assert.ThrowsAsync<Xunit.Sdk.XunitException>(
            () => CloudinaryIntegrationAssetCleanup.DeleteAllAsync(
                ["first", "second", "third"],
                key =>
                {
                    attempted.Add(key);
                    return key == "second"
                        ? Task.FromException(
                            new Exception(
                                "api_secret=secret https://signed.example"))
                        : Task.CompletedTask;
                }));

        Assert.Equal(["first", "second", "third"], attempted);
        Assert.Contains("1 test asset", exception.Message);
        Assert.DoesNotContain("secret", exception.Message);
        Assert.DoesNotContain("signed.example", exception.Message);
    }
}
