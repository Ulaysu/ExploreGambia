using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using ExploreGambia.API.Models.Configurations;
using Microsoft.Extensions.Options;
using System.Net;

namespace ExploreGambia.API.Services.PrivateDocuments.Cloudinary;

internal sealed class CloudinaryPrivateDocumentClient
    : ICloudinaryPrivateDocumentTransport
{
    private readonly CloudinaryDotNet.Cloudinary cloudinary;
    private readonly HttpClient httpClient;

    public CloudinaryPrivateDocumentClient(
        IOptions<CloudinaryPrivateDocumentStorageOptions> options,
        HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.httpClient = httpClient;
        var value = options.Value;
        cloudinary = new CloudinaryDotNet.Cloudinary(
            new Account(value.CloudName, value.ApiKey, value.ApiSecret))
        {
            Api = { Secure = true }
        };
    }

    public async Task<CloudinaryUploadResponse> UploadAsync(
        CloudinaryUploadRequest request,
        CancellationToken cancellationToken)
    {
        var parameters = new ImageUploadParams
        {
            File = new FileDescription(request.PublicId, request.Content),
            PublicId = request.PublicId,
            Type = request.DeliveryType,
            UseFilename = false,
            UniqueFilename = false,
            Overwrite = false,
            Transformation = null,
            Format = null
        };

        var result = await cloudinary.UploadAsync(parameters, cancellationToken);
        return new CloudinaryUploadResponse(
            result.PublicId,
            result.ResourceType,
            result.Type,
            result.Bytes,
            result.Format,
            result.Error?.Message,
            result.Url?.ToString(),
            result.SecureUrl?.ToString(),
            result.AssetId);
    }

    public async Task<CloudinaryReadResponse> OpenReadAsync(
        string publicId,
        CancellationToken cancellationToken)
    {
        var signedUrl = cloudinary.Api.UrlImgUp
            .Secure(true)
            .Signed(true)
            .Type("authenticated")
            .BuildUrl(publicId);
        if (!Uri.TryCreate(signedUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Cloud storage generated an unsafe delivery endpoint.");
        }

        var response = await httpClient.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            response.Dispose();
            throw new CloudinaryAssetNotFoundException();
        }

        response.EnsureSuccessStatusCode();
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return new CloudinaryReadResponse(
            stream,
            response.Content.Headers.ContentType?.MediaType,
            response.Content.Headers.ContentLength,
            () =>
            {
                response.Dispose();
                return ValueTask.CompletedTask;
            });
    }

    public async Task<CloudinaryDeleteResponse> DeleteAsync(
        CloudinaryDeleteRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await cloudinary.DestroyAsync(new DeletionParams(request.PublicId)
        {
            ResourceType = ResourceType.Image,
            Type = request.DeliveryType,
            Invalidate = request.Invalidate
        }).WaitAsync(cancellationToken);

        return new CloudinaryDeleteResponse(result.Result);
    }
}

internal sealed class CloudinaryAssetNotFoundException : Exception;
