using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class StoredDocumentResultTests
{
    [Fact]
    public void Constructor_WithValidMetadata_CreatesResult()
    {
        var result = new StoredDocumentResult(
            "provider-verification/opaque-key",
            "image/jpeg",
            128);

        Assert.Equal("provider-verification/opaque-key", result.StorageKey);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(128, result.SizeBytes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithInvalidStorageKey_Throws(string? storageKey)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => new StoredDocumentResult(storageKey!, "image/jpeg", 128));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithInvalidContentType_Throws(string? contentType)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => new StoredDocumentResult("opaque-key", contentType!, 128));
    }

    [Fact]
    public void Constructor_WithNegativeSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new StoredDocumentResult("opaque-key", "image/jpeg", -1));
    }
}
