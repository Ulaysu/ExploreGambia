using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

public sealed class PrivateDocumentStorageOptionsValidator
    : IValidateOptions<PrivateDocumentStorageOptions>
{
    private static readonly HashSet<string> SupportedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg",
            "image/png"
        };

    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg",
            ".jpeg",
            ".png"
        };

    public ValidateOptionsResult Validate(
        string? name,
        PrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (options.MaxFileSizeBytes <= 0)
        {
            failures.Add(
                $"{nameof(options.MaxFileSizeBytes)} must be greater than zero.");
        }

        ValidateAllowlist(
            options.AllowedContentTypes,
            nameof(options.AllowedContentTypes),
            failures);
        ValidateSupportedContentTypes(options.AllowedContentTypes, failures);
        ValidateAllowlist(
            options.AllowedExtensions,
            nameof(options.AllowedExtensions),
            failures);
        ValidateSupportedExtensions(options.AllowedExtensions, failures);

        if (!IsValidStoragePrefix(options.StoragePrefix))
        {
            failures.Add(
                $"{nameof(options.StoragePrefix)} must be a safe relative prefix.");
        }

        if (options.Provider is PrivateDocumentStorageProvider.Unspecified ||
            !Enum.IsDefined(options.Provider))
        {
            failures.Add(
                $"{nameof(options.Provider)} must select a supported provider.");
        }

        if (options.Provider == PrivateDocumentStorageProvider.Local &&
            (string.IsNullOrWhiteSpace(options.LocalStorageRoot) ||
             !Path.IsPathFullyQualified(options.LocalStorageRoot)))
        {
            failures.Add(
                $"{nameof(options.LocalStorageRoot)} must be an explicit, " +
                "fully-qualified path when the local provider is selected.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateAllowlist(
        string[]? values,
        string propertyName,
        ICollection<string> failures)
    {
        if (values is null || values.Length == 0)
        {
            failures.Add($"{propertyName} must contain at least one value.");
            return;
        }

        if (values.Any(string.IsNullOrWhiteSpace))
        {
            failures.Add($"{propertyName} must not contain blank values.");
        }
    }

    private static void ValidateSupportedContentTypes(
        string[]? contentTypes,
        ICollection<string> failures)
    {
        if (contentTypes is null ||
            contentTypes.Any(contentType =>
                !string.IsNullOrWhiteSpace(contentType) &&
                !SupportedContentTypes.Contains(contentType.Trim())))
        {
            failures.Add(
                $"{nameof(PrivateDocumentStorageOptions.AllowedContentTypes)} " +
                "contains an unsupported content type.");
        }
    }

    private static void ValidateSupportedExtensions(
        string[]? extensions,
        ICollection<string> failures)
    {
        if (extensions is null ||
            extensions.Any(extension =>
                !string.IsNullOrWhiteSpace(extension) &&
                !SupportedExtensions.Contains(extension.Trim())))
        {
            failures.Add(
                $"{nameof(PrivateDocumentStorageOptions.AllowedExtensions)} " +
                "contains an unsupported extension.");
        }
    }

    private static bool IsValidStoragePrefix(string? prefix)
    {
        const int maximumPrefixLength = 128;

        if (string.IsNullOrWhiteSpace(prefix) ||
            prefix.Length > maximumPrefixLength ||
            Path.IsPathRooted(prefix) ||
            prefix.Contains('\\') ||
            prefix.Any(char.IsControl))
        {
            return false;
        }

        var segments = prefix.Split('/');
        return segments.All(segment =>
            segment.Length > 0 &&
            segment is not "." and not ".." &&
            segment.All(character =>
                char.IsAsciiLetterOrDigit(character) ||
                character is '-' or '_'));
    }
}
