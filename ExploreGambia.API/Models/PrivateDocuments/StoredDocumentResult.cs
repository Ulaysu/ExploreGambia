namespace ExploreGambia.API.Models.PrivateDocuments;

/// <summary>
/// Describes a privately stored document without exposing provider-specific
/// identifiers, responses, or URLs.
/// </summary>
public sealed record StoredDocumentResult(
    string StorageKey,
    string ContentType,
    long SizeBytes);
