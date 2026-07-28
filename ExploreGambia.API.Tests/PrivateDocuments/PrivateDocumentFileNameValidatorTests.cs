using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentFileNameValidatorTests
{
    private readonly IPrivateDocumentFileNameValidator validator =
        CreateValidator();

    [Theory]
    [InlineData("passport.jpg")]
    [InlineData("passport.JPEG")]
    [InlineData("identity-card.png")]
    [InlineData("résumé photo.PNG")]
    public void Validate_WithAllowedFileName_Succeeds(string fileName)
    {
        validator.Validate(fileName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("folder/passport.jpg")]
    [InlineData(@"folder\passport.png")]
    [InlineData("../passport.jpg")]
    [InlineData(@"..\passport.png")]
    [InlineData("%2e%2e%2fpassport.jpg")]
    [InlineData("/passport.jpg")]
    [InlineData(@"\passport.png")]
    [InlineData(@"C:\Users\User\passport.jpg")]
    [InlineData("C:passport.jpg")]
    [InlineData("passport.jpg:stream")]
    [InlineData("passport\0.jpg")]
    [InlineData("passport\u202Egpj.png")]
    [InlineData("passport.pdf")]
    [InlineData("passport.svg")]
    [InlineData("passport")]
    [InlineData("passport.jpg.exe")]
    public void Validate_WithUnsafeOrUnsupportedFileName_Throws(
        string? fileName)
    {
        Assert.Throws<DocumentValidationException>(
            () => validator.Validate(fileName));
    }

    [Fact]
    public void Validate_WithOverlongFileName_Throws()
    {
        var fileName = $"{new string('a', 252)}.jpg";

        Assert.Throws<DocumentValidationException>(
            () => validator.Validate(fileName));
    }

    [Fact]
    public void Validate_WithRejectedFileName_DoesNotExposeInput()
    {
        const string fileName = "alice-private-passport.exe";

        var exception = Assert.Throws<DocumentValidationException>(
            () => validator.Validate(fileName));

        Assert.DoesNotContain(
            fileName,
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Constructor_WithEmptyExtensionConfiguration_ThrowsSafeError()
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                AllowedExtensions = []
            });

        var exception = Assert.Throws<DocumentConfigurationException>(
            () => new PrivateDocumentFileNameValidator(options));

        Assert.Equal(
            DocumentConfigurationException.SafeMessage,
            exception.Message);
    }

    private static PrivateDocumentFileNameValidator CreateValidator()
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                AllowedExtensions = [".jpg", ".jpeg", ".png"]
            });

        return new PrivateDocumentFileNameValidator(options);
    }
}
