using Most.Core.Entities.Content;

namespace Most.Application.Features.Content.Media.Models;

/// <summary>One stored WebP variant: absolute public URL and size.</summary>
public sealed record MediaVariantDto(string Url, int Width, int Height)
{
    /// <summary>All variants of an image, smallest first (<see cref="MediaAsset.VariantsFor"/>).</summary>
    public static IReadOnlyList<MediaVariantDto> For(string publicBaseUrl, string blobPath, int width, int height)
        => [.. MediaAsset.VariantsFor(width, height).Select(v => Create(publicBaseUrl, blobPath, v))];

    /// <summary>The smallest variant (at most 400 px wide), for lists.</summary>
    public static MediaVariantDto Thumbnail(string publicBaseUrl, string blobPath, int width, int height)
        => Create(publicBaseUrl, blobPath, MediaAsset.VariantsFor(width, height)[0]);

    private static MediaVariantDto Create(string publicBaseUrl, string blobPath, MediaVariantSize size)
        => new($"{publicBaseUrl}/{blobPath}/{size.Width}.webp", size.Width, size.Height);
}
