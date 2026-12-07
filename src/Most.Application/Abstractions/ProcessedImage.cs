namespace Most.Application.Abstractions;

/// <param name="ContentType">MIME type of the uploaded file, from its signature.</param>
/// <param name="Width">Width after EXIF orientation.</param>
/// <param name="Height">Height after EXIF orientation.</param>
/// <param name="SizeBytes">Size of the uploaded file.</param>
/// <param name="Variants">WebP variants, smallest first (<c>MediaAsset.VariantsFor</c>).</param>
public sealed record ProcessedImage(
    string ContentType,
    int Width,
    int Height,
    long SizeBytes,
    IReadOnlyList<ProcessedImageVariant> Variants);
