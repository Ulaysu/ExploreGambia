using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

/// <summary>
/// Loads private-document Cloudinary settings with environment-friendly
/// credential overrides.
/// </summary>
public sealed class CloudinaryPrivateDocumentStorageOptionsSetup(
    IConfiguration configuration)
    : IConfigureOptions<CloudinaryPrivateDocumentStorageOptions>
{
    public const string CloudNameEnvironmentKey =
        "PRIVATE_DOCUMENT_CLOUDINARY_CLOUD_NAME";
    public const string ApiKeyEnvironmentKey =
        "PRIVATE_DOCUMENT_CLOUDINARY_API_KEY";
    public const string ApiSecretEnvironmentKey =
        "PRIVATE_DOCUMENT_CLOUDINARY_API_SECRET";

    public void Configure(
        CloudinaryPrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        configuration
            .GetSection(
                CloudinaryPrivateDocumentStorageOptions.SectionName)
            .Bind(options);

        options.CloudName = ResolveCredential(
            CloudNameEnvironmentKey,
            "CLOUDINARY_CLOUD_NAME",
            options.CloudName);
        options.ApiKey = ResolveCredential(
            ApiKeyEnvironmentKey,
            "CLOUDINARY_API_KEY",
            options.ApiKey);
        options.ApiSecret = ResolveCredential(
            ApiSecretEnvironmentKey,
            "CLOUDINARY_API_SECRET",
            options.ApiSecret);
    }

    private string ResolveCredential(
        string dedicatedEnvironmentKey,
        string sharedEnvironmentKey,
        string configuredValue)
    {
        return configuration[dedicatedEnvironmentKey]
            ?? configuration[sharedEnvironmentKey]
            ?? configuredValue;
    }
}
