using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentValidatorTests
{
    private static readonly byte[] JpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

    private static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01];

    [Theory]
    [InlineData("passport.jpg", "image/jpeg")]
    [InlineData("passport.jpeg", "image/jpeg")]
    [InlineData("passport.JPEG", "IMAGE/JPEG")]
    public async Task ValidateAsync_WithValidJpeg_Succeeds(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(JpegBytes);
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            fileName,
            contentType);

        Assert.Same(content, result.Content);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(JpegBytes.Length, result.SizeBytes);
    }

    [Theory]
    [InlineData("passport.png", "image/jpeg")]
    [InlineData("passport.jpg", "image/png")]
    [InlineData("passport.png", "image/png")]
    public async Task ValidateAsync_WithJpegMetadataMismatch_Throws(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(JpegBytes);
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                fileName,
                contentType));
    }

    [Theory]
    [InlineData("passport.png", "image/png")]
    [InlineData("passport.PNG", "IMAGE/PNG")]
    public async Task ValidateAsync_WithValidPng_Succeeds(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(PngBytes);
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            fileName,
            contentType);

        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(PngBytes.Length, result.SizeBytes);
    }

    [Theory]
    [InlineData("passport.jpg", "image/png")]
    [InlineData("passport.png", "image/jpeg")]
    [InlineData("passport.jpg", "image/jpeg")]
    public async Task ValidateAsync_WithPngMetadataMismatch_Throws(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(PngBytes);
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                fileName,
                contentType));
    }

    private static PrivateDocumentValidator CreateValidator(
        long maximumSizeBytes = 5 * 1024 * 1024)
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                MaxFileSizeBytes = maximumSizeBytes,
                AllowedContentTypes = ["image/jpeg", "image/png"],
                AllowedExtensions = [".jpg", ".jpeg", ".png"]
            });
        var fileNameValidator =
            new PrivateDocumentFileNameValidator(options);

        return new PrivateDocumentValidator(
            fileNameValidator,
            options);
    }
}
