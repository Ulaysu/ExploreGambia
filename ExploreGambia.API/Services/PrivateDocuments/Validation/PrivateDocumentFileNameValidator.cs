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
    }
}
