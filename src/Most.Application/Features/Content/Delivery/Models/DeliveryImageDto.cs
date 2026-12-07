using Most.Application.Features.Content.Media.Models;

namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>The cover image: alternative text, size of the largest variant and all WebP variants, smallest first.</summary>
public sealed record DeliveryImageDto(string? Alt, int Width, int Height, IReadOnlyList<MediaVariantDto> Variants)
{
    /// <param name="publicMediaUrl"><c>IMediaStorage.PublicBaseUrl</c>.</param>
    public static DeliveryImageDto From(string publicMediaUrl, string blobPath, int width, int height, string? altText)
    {
        var variants = MediaVariantDto.For(publicMediaUrl, blobPath, width, height);
        var largest = variants[^1];
        return new DeliveryImageDto(altText, largest.Width, largest.Height, variants);
    }
}
