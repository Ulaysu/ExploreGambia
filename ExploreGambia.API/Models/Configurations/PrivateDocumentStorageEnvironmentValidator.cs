using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

internal sealed class PrivateDocumentStorageEnvironmentValidator(
    IHostEnvironment environment)
    : IValidateOptions<PrivateDocumentStorageOptions>
{
    public ValidateOptionsResult Validate(
        string? name,
        PrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return environment.IsProduction() &&
            options.Provider == PrivateDocumentStorageProvider.Local
            ? ValidateOptionsResult.Fail(
                "The local private-document provider is prohibited in production.")
            : ValidateOptionsResult.Success;
    }
}
