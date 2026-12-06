using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Most.Infrastructure.Media;

/// <summary>
/// Creates the media container with anonymous read of single blobs (no listing) when
/// <see cref="MediaOptions.CreateContainerOnStartup"/> is set: local development (Azurite) and tests.
/// In Azure the container is created by Bicep and the API identity has no right to create it.
/// </summary>
internal sealed partial class MediaContainerInitializer(
    BlobServiceClient blobService,
    IOptions<MediaOptions> options,
    ILogger<MediaContainerInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.CreateContainerOnStartup)
        {
            return;
        }

        var container = blobService.GetBlobContainerClient(options.Value.ContainerName);
        await container.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);
        LogContainerReady(logger, options.Value.ContainerName);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Media container {Container} is ready.")]
    private static partial void LogContainerReady(ILogger logger, string container);
}
