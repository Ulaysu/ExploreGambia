using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace ExploreGambia.API.Services.PrivateDocuments.Validation;

public sealed class PrivateDocumentFileNameValidator
    : IPrivateDocumentFileNameValidator
{
    private const int MaximumFileNameLength = 255;
    private readonly HashSet<string> allowedExtensions;

    public PrivateDocumentFileNameValidator(
        IOptions<PrivateDocumentStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var configuredExtensions = options.Value.AllowedExtensions;
        if (configuredExtensions is null ||
            configuredExtensions.Length == 0)
        {
            throw new DocumentConfigurationException();
        }

        allowedExtensions = new HashSet<string>(
            configuredExtensions,
            StringComparer.OrdinalIgnoreCase);
    }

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

        if (originalFileName.Length > MaximumFileNameLength ||
            originalFileName.Any(character =>
                char.IsControl(character) ||
                char.IsSurrogate(character) ||
                CharUnicodeInfo.GetUnicodeCategory(character) is
                    UnicodeCategory.Format))
        {
            throw new DocumentValidationException(
                "The original filename contains invalid characters.");
        }

        var extension = Path.GetExtension(originalFileName);
        if (string.IsNullOrEmpty(extension) ||
            !allowedExtensions.Contains(extension))
        {
            throw new DocumentValidationException(
                "The original filename has an unsupported extension.");
        }
    }
}
