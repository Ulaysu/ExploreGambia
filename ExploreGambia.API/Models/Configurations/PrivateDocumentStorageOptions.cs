using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Models.Configurations;

/// <summary>
/// Defines provider-independent limits and selection for private-document
/// storage.
/// </summary>
public sealed class PrivateDocumentStorageOptions
{
    public const string SectionName = "PrivateDocumentStorage";

    public long MaxFileSizeBytes { get; set; }

    public string[] AllowedContentTypes { get; set; } = [];

    public string[] AllowedExtensions { get; set; } = [];

    public string StoragePrefix { get; set; } = string.Empty;

    public PrivateDocumentStorageProvider Provider { get; set; }

    public string? LocalStorageRoot { get; set; }
}
