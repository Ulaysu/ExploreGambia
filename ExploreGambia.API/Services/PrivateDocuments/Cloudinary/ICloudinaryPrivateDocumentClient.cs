namespace ExploreGambia.API.Services.PrivateDocuments.Cloudinary;

internal interface ICloudinaryPrivateDocumentClient
{
    Task<CloudinaryUploadResponse> UploadAsync(
        CloudinaryUploadRequest request,
        CancellationToken cancellationToken);

    Task<CloudinaryReadResponse> OpenReadAsync(
        string publicId,
        CancellationToken cancellationToken);

    Task<CloudinaryDeleteResponse> DeleteAsync(
        CloudinaryDeleteRequest request,
        CancellationToken cancellationToken);
}

internal interface ICloudinaryPrivateDocumentTransport
    : ICloudinaryPrivateDocumentClient;

internal sealed record CloudinaryUploadRequest(
    Stream Content,
    string PublicId,
    string ContentType,
    string ResourceType = "image",
    string DeliveryType = "authenticated",
    bool ApplyTransformations = false);

internal sealed record CloudinaryUploadResponse(
    string? PublicId,
    string? ResourceType,
    string? DeliveryType,
    long Bytes,
    string? Format,
    string? Error,
    string? PublicUrl,
    string? SecureUrl,
    string? AssetId);

internal sealed class CloudinaryReadResponse(
    Stream content,
    string? contentType,
    long? sizeBytes,
    Func<ValueTask> disposeAsync)
{
    internal Stream Content { get; } = content;
    internal string? ContentType { get; } = contentType;
    internal long? SizeBytes { get; } = sizeBytes;
    internal Func<ValueTask> DisposeAsync { get; } = disposeAsync;
}

internal sealed record CloudinaryDeleteRequest(
    string PublicId,
    string ResourceType = "image",
    string DeliveryType = "authenticated",
    bool Invalidate = true);

internal sealed record CloudinaryDeleteResponse(string? Result);
