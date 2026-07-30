using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.Verification;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationPartialUploadFailureTests
{
    [Fact]
    public async Task UploadAsync_DeletesFrontWhenBackUploadFails()
    {
        var storage = new Mock<IPrivateDocumentStorage>();
        var uploadFailure = new IOException("back upload failed");
        storage.SetupSequence(value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredDocumentResult(
                "front-key",
                "image/jpeg",
                3))
            .ThrowsAsync(uploadFailure);
        var uploader = new GuideVerificationEvidenceUploader(
            storage.Object,
            Mock.Of<IOrphanedPrivateDocumentStore>(),
            NullLogger<GuideVerificationEvidenceUploader>.Instance);

        var actual = await Assert.ThrowsAsync<IOException>(
            () => uploader.UploadAsync(
                IdentityDocumentType.NationalId,
                File("front.jpg"),
                File("back.jpg"),
                new CancellationToken(canceled: false)));

        Assert.Same(uploadFailure, actual);
        storage.Verify(
            value => value.DeleteAsync(
                "front-key",
                CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task UploadAsync_PreservesUploadFailureWhenCleanupAlsoFails()
    {
        var storage = new Mock<IPrivateDocumentStorage>();
        var orphanStore = new Mock<IOrphanedPrivateDocumentStore>();
        var uploadFailure = new IOException("primary failure");
        storage.SetupSequence(value => value.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredDocumentResult(
                "front-key",
                "image/jpeg",
                3))
            .ThrowsAsync(uploadFailure);
        storage.Setup(value => value.DeleteAsync(
                "front-key",
                CancellationToken.None))
            .ThrowsAsync(new IOException("cleanup failure"));
        var uploader = new GuideVerificationEvidenceUploader(
            storage.Object,
            orphanStore.Object,
            NullLogger<GuideVerificationEvidenceUploader>.Instance);

        var actual = await Assert.ThrowsAsync<IOException>(
            () => uploader.UploadAsync(
                IdentityDocumentType.DriversLicence,
                File("front.jpg"),
                File("back.jpg")));

        Assert.Same(uploadFailure, actual);
        orphanStore.Verify(
            value => value.EnqueueAsync(
                "front-key",
                nameof(IOException),
                CancellationToken.None),
            Times.Once);
    }

    private static IFormFile File(string name)
    {
        var content = new MemoryStream([0xFF, 0xD8, 0xFF]);
        return new FormFile(content, 0, content.Length, "document", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };
    }
}
