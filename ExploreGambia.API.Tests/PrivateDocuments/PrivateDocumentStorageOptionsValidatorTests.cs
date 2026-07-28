using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageOptionsValidatorTests
{
    private readonly PrivateDocumentStorageOptionsValidator validator = new();

    [Fact]
    public void Validate_WithValidCloudinaryOptions_Succeeds()
    {
        var result = validator.Validate(name: null, CreateValidOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_WithValidLocalOptions_SucceedsGeneralValidation()
    {
        var options = CreateValidOptions();
        options.Provider = PrivateDocumentStorageProvider.Local;
        options.LocalStorageRoot = Path.Combine(
            Path.GetTempPath(),
            "exploregambia-private-documents");

        var result = validator.Validate(name: null, options);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void Validate_WithNonPositiveMaximumSize_Fails(long maximumSize)
    {
        var options = CreateValidOptions();
        options.MaxFileSizeBytes = maximumSize;

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.MaxFileSizeBytes),
                StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_WithEmptyContentTypeAllowlist_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedContentTypes = [];

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithNullContentTypeAllowlist_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedContentTypes = null!;

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithEmptyExtensionAllowlist_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedExtensions = [];

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithNullExtensionAllowlist_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedExtensions = null!;

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/absolute")]
    [InlineData("\\absolute")]
    [InlineData("C:\\private")]
    [InlineData("../private")]
    [InlineData("private/../documents")]
    [InlineData("private/./documents")]
    [InlineData("private//documents")]
    [InlineData("private/")]
    [InlineData("private:documents")]
    [InlineData("private documents")]
    [InlineData("private\u0000documents")]
    public void Validate_WithUnsafeStoragePrefix_Fails(string prefix)
    {
        var options = CreateValidOptions();
        options.StoragePrefix = prefix;

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithOversizedStoragePrefix_Fails()
    {
        var options = CreateValidOptions();
        options.StoragePrefix = new string('a', 129);

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Theory]
    [InlineData(PrivateDocumentStorageProvider.Unspecified)]
    [InlineData((PrivateDocumentStorageProvider)999)]
    public void Validate_WithUnsupportedProvider_Fails(
        PrivateDocumentStorageProvider provider)
    {
        var options = CreateValidOptions();
        options.Provider = provider;

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithUnsupportedContentType_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedContentTypes = ["application/pdf"];

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithUnsupportedExtension_Fails()
    {
        var options = CreateValidOptions();
        options.AllowedExtensions = [".pdf"];

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_WithMultipleInvalidValues_ReturnsAllFailureCategories()
    {
        var options = new PrivateDocumentStorageOptions();

        var result = validator.Validate(name: null, options);

        Assert.True(result.Failed);
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.MaxFileSizeBytes),
                StringComparison.Ordinal));
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.AllowedContentTypes),
                StringComparison.Ordinal));
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.AllowedExtensions),
                StringComparison.Ordinal));
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.StoragePrefix),
                StringComparison.Ordinal));
        Assert.Contains(
            result.Failures,
            failure => failure.Contains(
                nameof(PrivateDocumentStorageOptions.Provider),
                StringComparison.Ordinal));
    }

    private static PrivateDocumentStorageOptions CreateValidOptions()
    {
        return new PrivateDocumentStorageOptions
        {
            MaxFileSizeBytes = 5 * 1024 * 1024,
            AllowedContentTypes = ["image/jpeg", "image/png"],
            AllowedExtensions = [".jpg", ".jpeg", ".png"],
            StoragePrefix = "provider-verification",
            Provider = PrivateDocumentStorageProvider.Cloudinary
        };
    }
}
