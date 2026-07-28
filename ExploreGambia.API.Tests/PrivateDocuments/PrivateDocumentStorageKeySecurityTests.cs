using ExploreGambia.API.Services.PrivateDocuments;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageKeySecurityTests
{
    [Fact]
    public void GenerateKey_AcceptsNoClientOrPersonalData()
    {
        var method = typeof(IPrivateDocumentStorageKeyGenerator)
            .GetMethod(nameof(IPrivateDocumentStorageKeyGenerator.GenerateKey));

        Assert.NotNull(method);
        Assert.Empty(method.GetParameters());
    }
}
