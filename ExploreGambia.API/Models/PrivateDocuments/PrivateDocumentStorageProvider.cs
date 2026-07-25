namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Identifies an explicitly configured private-document storage provider.
/// </summary>
public enum PrivateDocumentStorageProvider
{
    /// <summary>
    /// No provider has been selected. Applications must reject this value
    /// during startup rather than falling back to a storage implementation.
    /// </summary>
    Unspecified = 0,

    /// <summary>
    /// Cloudinary storage using authenticated delivery.
    /// </summary>
    Cloudinary = 1,

    /// <summary>
    /// Private local storage intended only for development and automated tests.
    /// Production applications must reject this provider during startup.
    /// </summary>
    Local = 2
}
