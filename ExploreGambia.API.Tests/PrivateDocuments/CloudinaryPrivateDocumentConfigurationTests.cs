using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class CloudinaryPrivateDocumentConfigurationTests
{
    [Theory]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.CloudName))]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.ApiKey))]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.ApiSecret))]
    public async Task Startup_WithMissingCloudinaryCredential_Fails(
        string missingProperty)
    {
        var values = CreateValidConfiguration();
        values.Remove(
            $"{CloudinaryPrivateDocumentStorageOptions.SectionName}:" +
            missingProperty);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartOptionsValidationAsync(
                PrivateDocumentStorageProvider.Cloudinary,
                values));

        Assert.Contains(
            missingProperty,
            exception.Failures.Single(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.CloudName))]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.ApiKey))]
    [InlineData(nameof(CloudinaryPrivateDocumentStorageOptions.ApiSecret))]
    public async Task Startup_WithBlankCloudinaryCredential_Fails(
        string blankProperty)
    {
        var values = CreateValidConfiguration();
        values[
            $"{CloudinaryPrivateDocumentStorageOptions.SectionName}:" +
            blankProperty] = "   ";

        await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartOptionsValidationAsync(
                PrivateDocumentStorageProvider.Cloudinary,
                values));
    }

    [Fact]
    public async Task Startup_WithValidCloudinaryCredentials_Succeeds()
    {
        await StartOptionsValidationAsync(
            PrivateDocumentStorageProvider.Cloudinary,
            CreateValidConfiguration());
    }

    [Fact]
    public async Task Startup_WithLocalProvider_DoesNotRequireCloudinary()
    {
        await StartOptionsValidationAsync(
            PrivateDocumentStorageProvider.Local,
            new Dictionary<string, string?>());
    }

    [Fact]
    public async Task DedicatedEnvironmentKeys_OverrideSectionCredentials()
    {
        var values = CreateValidConfiguration();
        values[
            CloudinaryPrivateDocumentStorageOptionsSetup
                .CloudNameEnvironmentKey] = "environment-cloud";
        values[
            CloudinaryPrivateDocumentStorageOptionsSetup
                .ApiKeyEnvironmentKey] = "environment-key";
        values[
            CloudinaryPrivateDocumentStorageOptionsSetup
                .ApiSecretEnvironmentKey] = "environment-secret";

        var options = await StartOptionsValidationAsync(
            PrivateDocumentStorageProvider.Cloudinary,
            values);

        Assert.Equal("environment-cloud", options.CloudName);
        Assert.Equal("environment-key", options.ApiKey);
        Assert.Equal("environment-secret", options.ApiSecret);
    }

    [Fact]
    public async Task StartupValidation_DoesNotExposeCredentialValues()
    {
        const string sensitiveValue = "secret-value-with-control\u0001";
        var values = CreateValidConfiguration();
        values[
            $"{CloudinaryPrivateDocumentStorageOptions.SectionName}:ApiSecret"] =
            sensitiveValue;

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartOptionsValidationAsync(
                PrivateDocumentStorageProvider.Cloudinary,
                values));

        Assert.DoesNotContain(
            sensitiveValue,
            exception.Message,
            StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> CreateValidConfiguration() =>
        new()
        {
            [$"{CloudinaryPrivateDocumentStorageOptions.SectionName}:CloudName"] =
                "test-cloud",
            [$"{CloudinaryPrivateDocumentStorageOptions.SectionName}:ApiKey"] =
                "test-key",
            [$"{CloudinaryPrivateDocumentStorageOptions.SectionName}:ApiSecret"] =
                "test-secret"
        };

    private static async Task<CloudinaryPrivateDocumentStorageOptions>
        StartOptionsValidationAsync(
            PrivateDocumentStorageProvider provider,
            IDictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(
            Options.Create(
                new PrivateDocumentStorageOptions
                {
                    Provider = provider
                }));
        services.AddSingleton<
            IConfigureOptions<CloudinaryPrivateDocumentStorageOptions>,
            CloudinaryPrivateDocumentStorageOptionsSetup>();
        services.AddSingleton<
            IValidateOptions<CloudinaryPrivateDocumentStorageOptions>,
            CloudinaryPrivateDocumentStorageStartupValidator>();
        services
            .AddOptions<CloudinaryPrivateDocumentStorageOptions>()
            .ValidateOnStart();

        await using var serviceProvider =
            services.BuildServiceProvider();
        foreach (var hostedService in
            serviceProvider.GetServices<IHostedService>())
        {
            await hostedService.StartAsync(CancellationToken.None);
        }

        return serviceProvider
            .GetRequiredService<
                IOptions<CloudinaryPrivateDocumentStorageOptions>>()
            .Value;
    }
}
