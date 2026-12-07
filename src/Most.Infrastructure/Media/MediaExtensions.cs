using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Media;

internal static class MediaExtensions
{
    public static IServiceCollection AddMedia(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MediaOptions>()
            .Bind(configuration.GetSection(MediaOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MediaOptions>>().Value;
            return string.IsNullOrWhiteSpace(options.ConnectionString)
                ? new BlobServiceClient(options.BlobServiceUri, Credential(options))
                : new BlobServiceClient(options.ConnectionString);
        });

        services.AddSingleton<IMediaStorage, BlobMediaStorage>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddHostedService<MediaContainerInitializer>();

        return services;
    }

    // In Azure: the user-assigned identity of the Container App, selected by its client id (as the backup job).
    private static TokenCredential Credential(MediaOptions options)
        => string.IsNullOrWhiteSpace(options.ManagedIdentityClientId)
            ? new DefaultAzureCredential()
            : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(options.ManagedIdentityClientId));
}
