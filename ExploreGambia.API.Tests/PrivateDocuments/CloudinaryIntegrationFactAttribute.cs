namespace ExploreGambia.API.Tests.PrivateDocuments;

[AttributeUsage(AttributeTargets.Method)]
public sealed class CloudinaryIntegrationFactAttribute : FactAttribute
{
    public const string EnableVariable =
        "RUN_CLOUDINARY_PRIVATE_INTEGRATION_TESTS";
    private static readonly string[] RequiredVariables =
    [
        "PRIVATE_DOCUMENT_CLOUDINARY_CLOUD_NAME",
        "PRIVATE_DOCUMENT_CLOUDINARY_API_KEY",
        "PRIVATE_DOCUMENT_CLOUDINARY_API_SECRET"
    ];

    public CloudinaryIntegrationFactAttribute()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable(EnableVariable),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            Skip = $"Set {EnableVariable}=true and private Cloudinary test credentials to run.";
            return;
        }

        var missing = RequiredVariables.Where(variable =>
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(variable)));
        if (missing.Any())
        {
            Skip = "Missing opt-in Cloudinary integration credentials: " +
                string.Join(", ", missing);
        }
    }
}

internal static class CloudinaryIntegrationAssetCleanup
{
    internal static async Task DeleteAllAsync(
        IEnumerable<string> storageKeys,
        Func<string, Task> deleteAsync)
    {
        var cleanupFailureCount = 0;
        foreach (var key in storageKeys.Distinct(StringComparer.Ordinal))
        {
            try
            {
                await deleteAsync(key);
            }
            catch
            {
                cleanupFailureCount++;
            }
        }

        if (cleanupFailureCount > 0)
        {
            throw new Xunit.Sdk.XunitException(
                $"Cloudinary integration cleanup failed for " +
                $"{cleanupFailureCount} test asset(s). Provider details were redacted.");
        }
    }
}
