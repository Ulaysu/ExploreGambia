using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

public sealed class PrivateDocumentStorageOptionsValidator
    : IValidateOptions<PrivateDocumentStorageOptions>
{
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
        ValidateAllowlist(
            options.AllowedExtensions,
            nameof(options.AllowedExtensions),
            failures);

        if (string.IsNullOrWhiteSpace(options.StoragePrefix))
        {
            failures.Add($"{nameof(options.StoragePrefix)} is required.");
        }

        if (options.Provider is PrivateDocumentStorageProvider.Unspecified ||
            !Enum.IsDefined(options.Provider))
        {
            failures.Add(
                $"{nameof(options.Provider)} must select a supported provider.");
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
}
