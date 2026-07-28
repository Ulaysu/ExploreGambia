using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace ExploreGambia.API.Services.PrivateDocuments;

public sealed class PrivateDocumentStorageKeyGenerator
    : IPrivateDocumentStorageKeyGenerator
{
    private readonly string prefix;
    private readonly TimeProvider timeProvider;

    public PrivateDocumentStorageKeyGenerator(
        IOptions<PrivateDocumentStorageOptions> options,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        prefix = options.Value.StoragePrefix;
        if (string.IsNullOrWhiteSpace(prefix))
        {
            throw new DocumentConfigurationException();
        }

        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string GenerateKey()
    {
        var now = timeProvider.GetUtcNow();
        var year = now.Year.ToString("D4", CultureInfo.InvariantCulture);
        var month = now.Month.ToString("D2", CultureInfo.InvariantCulture);
        var randomId = Guid.NewGuid().ToString("N");

        return string.Join('/', prefix, year, month, randomId);
    }
}
