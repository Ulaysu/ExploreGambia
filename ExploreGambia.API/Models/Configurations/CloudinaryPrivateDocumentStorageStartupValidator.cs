using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Models.Configurations;

public sealed class CloudinaryPrivateDocumentStorageStartupValidator(
    IOptions<PrivateDocumentStorageOptions> storageOptions)
    : IValidateOptions<CloudinaryPrivateDocumentStorageOptions>
{
    private readonly CloudinaryPrivateDocumentStorageOptionsValidator
        credentialValidator = new();

    public ValidateOptionsResult Validate(
        string? name,
        CloudinaryPrivateDocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return storageOptions.Value.Provider ==
            PrivateDocumentStorageProvider.Cloudinary
            ? credentialValidator.Validate(name, options)
            : ValidateOptionsResult.Success;
    }
}
