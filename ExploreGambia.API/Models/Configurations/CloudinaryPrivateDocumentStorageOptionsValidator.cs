using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

public sealed class CloudinaryPrivateDocumentStorageOptionsValidator
    : IValidateOptions<CloudinaryPrivateDocumentStorageOptions>
{
    public ValidateOptionsResult Validate(
        string? name,
        CloudinaryPrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        ValidateCredential(
            options.CloudName,
            nameof(options.CloudName),
            maximumLength: 255,
            failures);
        ValidateCredential(
            options.ApiKey,
            nameof(options.ApiKey),
            maximumLength: 255,
            failures);
        ValidateCredential(
            options.ApiSecret,
            nameof(options.ApiSecret),
            maximumLength: 1_024,
            failures);

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateCredential(
        string? value,
        string propertyName,
        int maximumLength,
        ICollection<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > maximumLength ||
            value.Any(char.IsControl))
        {
            failures.Add(
                $"{propertyName} must contain a valid Cloudinary credential.");
        }
    }
}
