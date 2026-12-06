using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;

namespace Most.Infrastructure.Media;

/// <summary><see cref="IMediaStorage"/> on Azure Blob Storage (Azurite locally).</summary>
internal sealed class BlobMediaStorage(BlobServiceClient blobService, IOptions<MediaOptions> options) : IMediaStorage
{
    /// <summary>A file at an address never changes: browsers and a future CDN may keep it for a year.</summary>
    internal const string CacheControl = "public, max-age=31536000, immutable";

    private readonly BlobContainerClient _container = blobService.GetBlobContainerClient(options.Value.ContainerName);

    public string PublicBaseUrl { get; } = options.Value.PublicBaseUrl.TrimEnd('/');

    public async Task SaveVariantsAsync(string blobPath, IReadOnlyList<ProcessedImageVariant> variants, CancellationToken cancellationToken)
    {
        foreach (var variant in variants)
        {
            await _container.GetBlobClient(BlobName(blobPath, variant.Width)).UploadAsync(
                BinaryData.FromBytes(variant.Content),
                new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = MediaAsset.VariantContentType, CacheControl = CacheControl },
                    // Immutable files: never overwrite an existing one.
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
                },
                cancellationToken);
        }
    }

    public async Task DeleteVariantsAsync(string blobPath, IEnumerable<int> widths, CancellationToken cancellationToken)
    {
        foreach (var width in widths)
        {
            await _container.GetBlobClient(BlobName(blobPath, width)).DeleteIfExistsAsync(cancellationToken: cancellationToken);
        }
    }

    internal static string BlobName(string blobPath, int width) => $"{blobPath}/{width}.webp";
}
