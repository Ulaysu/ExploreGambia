using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

internal static class PrivateDocumentStorageServiceCollectionExtensions
{
    internal static IServiceCollection AddPrivateDocumentStorage(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton<
            IPostConfigureOptions<PrivateDocumentStorageOptions>,
            PrivateDocumentStorageOptionsNormalizer>();
        services.AddSingleton<
            IValidateOptions<PrivateDocumentStorageOptions>,
            PrivateDocumentStorageOptionsValidator>();
        services.AddSingleton<
            IValidateOptions<PrivateDocumentStorageOptions>,
            PrivateDocumentStorageEnvironmentValidator>();
        services
            .AddOptions<PrivateDocumentStorageOptions>()
            .Bind(configuration.GetSection(
                PrivateDocumentStorageOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<
            IConfigureOptions<CloudinaryPrivateDocumentStorageOptions>,
            CloudinaryPrivateDocumentStorageOptionsSetup>();
        services.AddSingleton<
            IValidateOptions<CloudinaryPrivateDocumentStorageOptions>,
            CloudinaryPrivateDocumentStorageStartupValidator>();
        services
            .AddOptions<CloudinaryPrivateDocumentStorageOptions>()
            .ValidateOnStart();

        services.AddSingleton<
            IPrivateDocumentFileNameValidator,
            PrivateDocumentFileNameValidator>();
        services.AddSingleton<
            IPrivateDocumentValidator,
            PrivateDocumentValidator>();
        services.AddSingleton<
            IPrivateDocumentStorageKeyGenerator,
            PrivateDocumentStorageKeyGenerator>();

        services.AddHttpClient<CloudinaryPrivateDocumentClient>();
        services.AddTransient<ICloudinaryPrivateDocumentTransport>(
            serviceProvider =>
                serviceProvider.GetRequiredService<
                    CloudinaryPrivateDocumentClient>());
        services.AddTransient<
            ICloudinaryPrivateDocumentClient,
            ResilientCloudinaryPrivateDocumentClient>();
        services.AddScoped<CloudinaryPrivateDocumentStorage>();

        // The local implementation can be constructed only outside production.
        // It is never a fallback for a failed or misconfigured cloud provider.
        if (!environment.IsProduction())
        {
            services.AddScoped<LocalPrivateDocumentStorage>();
        }

        services.AddScoped<IPrivateDocumentStorage>(serviceProvider =>
        {
            var provider = serviceProvider
                .GetRequiredService<IOptions<PrivateDocumentStorageOptions>>()
                .Value.Provider;

            IPrivateDocumentStorage selected = provider switch
            {
                PrivateDocumentStorageProvider.Cloudinary =>
                    serviceProvider.GetRequiredService<
                        CloudinaryPrivateDocumentStorage>(),
                PrivateDocumentStorageProvider.Local
                    when !environment.IsProduction() =>
                    serviceProvider.GetRequiredService<
                        LocalPrivateDocumentStorage>(),
                PrivateDocumentStorageProvider.Local =>
                    throw new OptionsValidationException(
                        PrivateDocumentStorageOptions.SectionName,
                        typeof(PrivateDocumentStorageOptions),
                        ["The local private-document provider is prohibited in production."]),
                _ => throw new OptionsValidationException(
                    PrivateDocumentStorageOptions.SectionName,
                    typeof(PrivateDocumentStorageOptions),
                    ["A supported private-document provider must be selected."])
            };

            return new ObservedPrivateDocumentStorage(
                selected,
                provider,
                serviceProvider.GetRequiredService<
                    ILogger<ObservedPrivateDocumentStorage>>());
        });

        return services;
    }
}
