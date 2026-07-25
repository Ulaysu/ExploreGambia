using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

public sealed class PrivateDocumentStorageOptionsNormalizer
    : IPostConfigureOptions<PrivateDocumentStorageOptions>
{
    public void PostConfigure(
        string? name,
        PrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.AllowedContentTypes = NormalizeContentTypes(
            options.AllowedContentTypes);
    }

    private static string[] NormalizeContentTypes(string[]? contentTypes)
    {
        return contentTypes?
            .Select(contentType => contentType.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray()
            ?? [];
    }
}
