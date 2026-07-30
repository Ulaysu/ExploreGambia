using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.Verification;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationEvidenceRequirementTests
{
    private readonly Mock<IPrivateDocumentStorage> storage = new();
    private readonly Mock<IOrphanedPrivateDocumentStore> orphanStore = new();

    [Fact]
    public async Task UploadAsync_RejectsMissingFrontBeforeStorage()
    {
        var uploader = CreateUploader();

        var exception = await Assert.ThrowsAsync<
            VerificationSubmissionValidationException>(
            () => uploader.UploadAsync(
                IdentityDocumentType.Passport,
                null,
                null));

        Assert.Contains("DocumentFront", exception.Errors.Keys);
        storage.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(IdentityDocumentType.NationalId)]
    [InlineData(IdentityDocumentType.DriversLicence)]
    public async Task UploadAsync_RequiresBackForTwoSidedDocuments(
        IdentityDocumentType documentType)
    {
        ArrangeSuccessfulUpload("front-key");
        var uploader = CreateUploader();

        var exception = await Assert.ThrowsAsync<
            VerificationSubmissionValidationException>(
            () => uploader.UploadAsync(
                documentType,
                FormFile("front.jpg"),
                null));

        Assert.Contains("DocumentBack", exception.Errors.Keys);
        storage.Verify(
            value => value.DeleteAsync(
                "front-key",
                CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task UploadAsync_AllowsPassportWithoutBack()
    {
        ArrangeSuccessfulUpload("front-key");
        var uploader = CreateUploader();

        var result = await uploader.UploadAsync(
            IdentityDocumentType.Passport,
            FormFile("front.jpg"),
            null);

        Assert.Equal("front-key", result.FrontStorageKey);
        Assert.Null(result.BackStorageKey);
        storage.Verify(
            value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UploadAsync_RejectsPassportBackAndCleansFront()
    {
        ArrangeSuccessfulUpload("front-key");
        var uploader = CreateUploader();

        var exception = await Assert.ThrowsAsync<
            VerificationSubmissionValidationException>(
            () => uploader.UploadAsync(
                IdentityDocumentType.Passport,
                FormFile("front.jpg"),
                FormFile("back.jpg")));

        Assert.Contains("DocumentBack", exception.Errors.Keys);
        storage.Verify(
            value => value.DeleteAsync(
                "front-key",
                CancellationToken.None),
            Times.Once);
        storage.Verify(
            value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UploadAsync_AcceptsFrontAndBackForNationalId()
    {
        storage.SetupSequence(value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("front-key"))
            .ReturnsAsync(Result("back-key"));
        var uploader = CreateUploader();

        var result = await uploader.UploadAsync(
            IdentityDocumentType.NationalId,
            FormFile("front.jpg"),
            FormFile("back.jpg"));

        Assert.Equal("front-key", result.FrontStorageKey);
        Assert.Equal("back-key", result.BackStorageKey);
    }

    private GuideVerificationEvidenceUploader CreateUploader() =>
        new(
            storage.Object,
            orphanStore.Object,
            NullLogger<GuideVerificationEvidenceUploader>.Instance);

    private void ArrangeSuccessfulUpload(string key) =>
        storage.Setup(value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(key));

    private static StoredDocumentResult Result(string key) =>
        new(key, "image/jpeg", 3);

    private static IFormFile FormFile(string name)
    {
        var content = new MemoryStream([0xFF, 0xD8, 0xFF]);
        return new FormFile(content, 0, content.Length, "document", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };
    }
}
