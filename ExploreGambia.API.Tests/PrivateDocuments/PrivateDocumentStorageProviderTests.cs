using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageProviderTests
{
    [Fact]
    public void DefaultValue_IsUnspecified()
    {
        Assert.Equal(
            PrivateDocumentStorageProvider.Unspecified,
            default(PrivateDocumentStorageProvider));
    }

    [Fact]
    public void SelectableProviders_AreCloudinaryAndLocal()
    {
        var selectableProviders = Enum
            .GetValues<PrivateDocumentStorageProvider>()
            .Where(provider =>
                provider is not PrivateDocumentStorageProvider.Unspecified)
            .ToArray();

        Assert.Equal(
            [
                PrivateDocumentStorageProvider.Cloudinary,
                PrivateDocumentStorageProvider.Local
            ],
            selectableProviders);
    }
}
