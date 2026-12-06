namespace Most.Application.Abstractions;

/// <summary>
/// Turns an uploaded image into the WebP variants that are stored (spec 005, "Zdjęcia"): the type is checked by the
/// file signature, EXIF orientation is applied and every piece of metadata (EXIF with GPS, XMP, ICC) is dropped.
/// Invalid input is refused with a <c>DomainException</c> (<c>content.media_*</c> codes).
/// </summary>
public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(Stream source, CancellationToken cancellationToken);
}
