using ExploreGambia.API.Exceptions;

namespace ExploreGambia.API.Services.PrivateDocuments.Validation;

public sealed class PrivateDocumentFileNameValidator
    : IPrivateDocumentFileNameValidator
{
    public void Validate(string? originalFileName)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            throw new DocumentValidationException(
                "An original filename is required.");
        }

        if (originalFileName.Contains('/') ||
            originalFileName.Contains('\\'))
        {
            throw new DocumentValidationException(
                "The original filename must not contain directory separators.");
        }

        if (originalFileName.Contains("..", StringComparison.Ordinal) ||
            originalFileName.Contains(
                "%2e",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new DocumentValidationException(
                "The original filename must not contain path traversal sequences.");
        }

        if (Path.IsPathRooted(originalFileName) ||
            originalFileName.Contains(':'))
        {
            throw new DocumentValidationException(
                "The original filename must not be rooted or drive-qualified.");
        }
    }
}
