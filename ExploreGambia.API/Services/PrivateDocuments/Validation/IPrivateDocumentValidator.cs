using ExploreGambia.API.Models.PrivateDocuments;

namespace ExploreGambia.API.Services.PrivateDocuments.Validation;

/// <summary>
/// Validates untrusted upload metadata and content before provider invocation.
/// </summary>
public interface IPrivateDocumentValidator
{
    /// <summary>
    /// Validates an upload and returns provider-ready content.
    /// </summary>
    /// <remarks>
    /// Callers must asynchronously dispose the returned result. The validator
    /// never takes ownership of <paramref name="content"/>. On failure, no
    /// storage provider may be invoked.
    /// </remarks>
    ValueTask<ValidatedPrivateDocument> ValidateAsync(
        Stream? content,
        string? originalFileName,
        string? contentType,
        CancellationToken cancellationToken = default);
}
