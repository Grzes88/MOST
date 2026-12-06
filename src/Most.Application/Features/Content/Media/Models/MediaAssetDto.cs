using System.Linq.Expressions;
using Most.Core.Entities.Content;

namespace Most.Application.Features.Content.Media.Models;

/// <param name="ContentType">MIME type of the uploaded file; every variant is <c>image/webp</c>.</param>
/// <param name="Width">Width of the uploaded image after EXIF orientation.</param>
/// <param name="Height">Height of the uploaded image after EXIF orientation.</param>
/// <param name="Variants">WebP variants with absolute URLs, smallest first.</param>
public sealed record MediaAssetDto(
    Guid Id,
    string ContentType,
    int Width,
    int Height,
    long SizeBytes,
    string? AltText,
    IReadOnlyList<MediaVariantDto> Variants,
    DateTimeOffset CreatedAt)
{
    /// <param name="publicBaseUrl"><c>IMediaStorage.PublicBaseUrl</c>; URLs are built after the query (client side).</param>
    public static Expression<Func<MediaAsset, MediaAssetDto>> AsDto(string publicBaseUrl) =>
        m => new MediaAssetDto(
            m.Id,
            m.ContentType,
            m.Width,
            m.Height,
            m.SizeBytes,
            m.AltText,
            MediaVariantDto.For(publicBaseUrl, m.BlobPath, m.Width, m.Height),
            m.CreatedAt);
}
