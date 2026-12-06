using Most.Core.Common;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>
/// An uploaded image of a workspace. Only its WebP variants are stored (see <see cref="Variants"/>), under
/// <see cref="BlobPath"/>; the original file is not kept. Deleted together with its files when no content uses it.
/// </summary>
public sealed class MediaAsset : IWorkspaceOwned
{
    public const int AltTextMaxLength = 200;
    public const int ContentTypeMaxLength = 50;
    public const int BlobPathMaxLength = 100;

    /// <summary>Largest accepted upload: 10 MB.</summary>
    public const long MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>Largest accepted image (width × height), against decompression bombs: 40 megapixels.</summary>
    public const long MaxPixels = 40_000_000;

    /// <summary>Content type of every stored variant.</summary>
    public const string VariantContentType = "image/webp";

    /// <summary>Widths of the variants; an image narrower than one gets a variant of its own width instead.</summary>
    public static readonly IReadOnlyList<int> VariantWidths = [400, 800, 1600];

    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }

    /// <summary>MIME type of the uploaded file (by its signature): image/jpeg, image/png or image/webp.</summary>
    public string ContentType { get; private set; } = null!;

    /// <summary>Width of the uploaded image after EXIF orientation.</summary>
    public int Width { get; private set; }

    /// <summary>Height of the uploaded image after EXIF orientation.</summary>
    public int Height { get; private set; }

    /// <summary>Size of the uploaded file.</summary>
    public long SizeBytes { get; private set; }
    public string? AltText { get; private set; }

    /// <summary>Prefix of the variant files in the media container: <c>{workspaceId}/{assetId}</c>.</summary>
    public string BlobPath { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }

    private MediaAsset() { } // EF Core

    public static MediaAsset Create(
        Guid workspaceId,
        Guid actorId,
        string contentType,
        int width,
        int height,
        long sizeBytes,
        string? altText,
        DateTimeOffset now)
    {
        if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
        {
            throw new DomainException(ContentErrors.MediaTooManyPixels, new { MaxMegapixels = MaxPixels / 1_000_000 });
        }

        if (sizeBytes is <= 0 or > MaxFileBytes)
        {
            throw new DomainException(ContentErrors.MediaTooLarge, new { MaxMegabytes = MaxFileBytes / (1024 * 1024) });
        }

        var id = Guid.CreateVersion7();
        return new MediaAsset
        {
            Id = id,
            WorkspaceId = workspaceId,
            ContentType = contentType,
            Width = width,
            Height = height,
            SizeBytes = sizeBytes,
            AltText = ValidAltText(altText),
            BlobPath = $"{workspaceId:D}/{id:D}",
            CreatedAt = now,
            CreatedBy = actorId
        };
    }

    public void ChangeAltText(string? altText) => AltText = ValidAltText(altText);

    /// <summary>The stored variants of this image, smallest first.</summary>
    public IReadOnlyList<MediaVariantSize> Variants() => VariantsFor(Width, Height);

    /// <summary>
    /// Variant sizes of a <paramref name="width"/> × <paramref name="height"/> image: each of
    /// <see cref="VariantWidths"/>, never wider than the image (no upscaling), without duplicates; heights keep
    /// the aspect ratio. A 600 px wide image gets 400 and 600, a 300 px wide one only 300.
    /// </summary>
    public static IReadOnlyList<MediaVariantSize> VariantsFor(int width, int height)
        => [.. VariantWidths
            .Select(w => Math.Min(w, width))
            .Distinct()
            .Select(w => new MediaVariantSize(w, Math.Max(1, (int)Math.Round((double)height * w / width, MidpointRounding.AwayFromZero))))];

    private static string? ValidAltText(string? altText)
    {
        var trimmed = altText?.Trim();
        if (trimmed.IsNotSet())
        {
            return null;
        }

        return trimmed.Length <= AltTextMaxLength
            ? trimmed
            : throw new DomainException(ContentErrors.MediaAltTextTooLong, new { MaxLength = AltTextMaxLength });
    }
}
