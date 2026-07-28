namespace ExploreGambia.API.Models.Configurations;

/// <summary>
/// Contains Cloudinary-specific settings for private-document storage.
/// </summary>
/// <remarks>
/// Credentials are isolated from provider-independent storage policy and must
/// never be logged, serialized into API responses, or committed to source.
/// </remarks>
public sealed class CloudinaryPrivateDocumentStorageOptions
{
    public const string SectionName =
        "PrivateDocumentStorage:Cloudinary";

    public string CloudName { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;
}
