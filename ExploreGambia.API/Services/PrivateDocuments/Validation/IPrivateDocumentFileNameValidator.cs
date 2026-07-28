using ExploreGambia.API.Exceptions;

namespace ExploreGambia.API.Services.PrivateDocuments.Validation;

/// <summary>
/// Validates an untrusted original filename before private-document storage.
/// </summary>
/// <remarks>
/// The filename is validation input only. Implementations must not use it to
/// generate a storage key, provider identifier, folder, or filesystem path.
/// </remarks>
public interface IPrivateDocumentFileNameValidator
{
    /// <summary>
    /// Validates the complete client-supplied filename.
    /// </summary>
    /// <exception cref="DocumentValidationException">
    /// Thrown when the filename is not safe and supported.
    /// </exception>
    void Validate(string? originalFileName);
}
