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
