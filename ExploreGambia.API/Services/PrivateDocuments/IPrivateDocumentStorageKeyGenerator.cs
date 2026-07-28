namespace ExploreGambia.API.Services.PrivateDocuments;

/// <summary>
/// Generates opaque, collision-resistant, server-controlled storage keys.
/// </summary>
public interface IPrivateDocumentStorageKeyGenerator
{
    /// <remarks>
    /// This method intentionally accepts no client or personal data.
    /// </remarks>
    string GenerateKey();
}
