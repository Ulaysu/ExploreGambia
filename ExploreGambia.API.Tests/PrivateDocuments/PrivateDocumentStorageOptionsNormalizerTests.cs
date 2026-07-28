using ExploreGambia.API.Models.Configurations;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageOptionsNormalizerTests
{
    [Fact]
    public void PostConfigure_NormalizesContentTypesCaseInsensitively()
    {
        var options = new PrivateDocumentStorageOptions
        {
            AllowedContentTypes =
            [
                " IMAGE/JPEG ",
                "image/png",
                "Image/Jpeg"
            ]
        };

        new PrivateDocumentStorageOptionsNormalizer()
            .PostConfigure(name: null, options);

        Assert.Equal(
            ["image/jpeg", "image/png"],
            options.AllowedContentTypes);
    }

    [Fact]
    public void PostConfigure_WithNullContentTypes_UsesEmptyAllowlist()
    {
        var options = new PrivateDocumentStorageOptions
        {
            AllowedContentTypes = null!
        };

        new PrivateDocumentStorageOptionsNormalizer()
            .PostConfigure(name: null, options);

        Assert.Empty(options.AllowedContentTypes);
    }

    [Fact]
    public void PostConfigure_NormalizesExtensionsAndLeadingDots()
    {
        var options = new PrivateDocumentStorageOptions
        {
            AllowedExtensions = [" JPG ", ".PNG", "jpeg", ".jpg"]
        };

        new PrivateDocumentStorageOptionsNormalizer()
            .PostConfigure(name: null, options);

        Assert.Equal(
            [".jpg", ".png", ".jpeg"],
            options.AllowedExtensions);
    }

    [Fact]
    public void PostConfigure_WithNullExtensions_UsesEmptyAllowlist()
    {
        var options = new PrivateDocumentStorageOptions
        {
            AllowedExtensions = null!
        };

        new PrivateDocumentStorageOptionsNormalizer()
            .PostConfigure(name: null, options);

        Assert.Empty(options.AllowedExtensions);
    }
}
