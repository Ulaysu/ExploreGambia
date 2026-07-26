using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageDependencyInjectionTests
{
    [Theory]
    [InlineData("Development", "Local", typeof(LocalPrivateDocumentStorage))]
    [InlineData("Development", "Cloudinary", typeof(CloudinaryPrivateDocumentStorage))]
    [InlineData("Production", "Cloudinary", typeof(CloudinaryPrivateDocumentStorage))]
    public void Registration_ResolvesExactlyConfiguredProvider(
        string environmentName,
        string provider,
        Type expectedType)
    {
        using var services = BuildProvider(environmentName, provider);

        var storage = services.GetRequiredService<IPrivateDocumentStorage>();

        var observed = Assert.IsType<ObservedPrivateDocumentStorage>(storage);
        Assert.IsType(expectedType, observed.Inner);
        Assert.NotNull(services.GetRequiredService<IPrivateDocumentValidator>());
        Assert.NotNull(services.GetRequiredService<IPrivateDocumentFileNameValidator>());
        Assert.NotNull(services.GetRequiredService<IPrivateDocumentStorageKeyGenerator>());
    }

    [Fact]
    public void Registration_KeepsPublicAndPrivateServicesTypeSeparated()
    {
        Assert.False(typeof(IMediaService).IsAssignableFrom(
            typeof(IPrivateDocumentStorage)));
        Assert.False(typeof(IPrivateDocumentStorage).IsAssignableFrom(
            typeof(IMediaService)));
    }

    [Theory]
    [InlineData("Production", "Local", true, 1024)]
    [InlineData("Production", "999", true, 1024)]
    [InlineData("Production", "Cloudinary", false, 1024)]
    [InlineData("Production", "Cloudinary", true, 0)]
    public void Production_InvalidOrUnsafeConfigurationFailsResolution(
        string environment,
        string provider,
        bool includeCredentials,
        long maximumSize)
    {
        using var services = BuildProvider(
            environment, provider, includeCredentials, maximumSize);

        Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IPrivateDocumentStorage>());
    }

    [Fact]
    public void CloudinaryFailure_DoesNotResolveOrFallbackToLocal()
    {
        using var services = BuildProvider(
            "Development", "Cloudinary", includeCredentials: false);

        Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IPrivateDocumentStorage>());
        Assert.IsType<LocalPrivateDocumentStorage>(
            services.GetRequiredService<LocalPrivateDocumentStorage>());
    }

    private static ServiceProvider BuildProvider(
        string environment,
        string provider,
        bool includeCredentials = true,
        long maximumSize = 1024)
    {
        var values = new Dictionary<string, string?>
        {
            ["PrivateDocumentStorage:MaxFileSizeBytes"] =
                maximumSize.ToString(),
            ["PrivateDocumentStorage:AllowedContentTypes:0"] = "image/jpeg",
            ["PrivateDocumentStorage:AllowedContentTypes:1"] = "image/png",
            ["PrivateDocumentStorage:AllowedExtensions:0"] = ".jpg",
            ["PrivateDocumentStorage:AllowedExtensions:1"] = ".png",
            ["PrivateDocumentStorage:StoragePrefix"] = "provider-verification",
            ["PrivateDocumentStorage:Provider"] = provider,
            ["PrivateDocumentStorage:LocalStorageRoot"] =
                Path.GetFullPath(Path.Combine(Path.GetTempPath(), "private-documents"))
        };
        if (includeCredentials)
        {
            values["PrivateDocumentStorage:Cloudinary:CloudName"] = "cloud";
            values["PrivateDocumentStorage:Cloudinary:ApiKey"] = "key";
            values["PrivateDocumentStorage:Cloudinary:ApiSecret"] = "secret";
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        var hostEnvironment = new TestEnvironment(environment);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHostEnvironment>(hostEnvironment);
        services.AddPrivateDocumentStorage(configuration, hostEnvironment);
        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = false
            });
    }

    private sealed class TestEnvironment(string environmentName)
        : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider
            ContentRootFileProvider { get; set; } =
                new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
