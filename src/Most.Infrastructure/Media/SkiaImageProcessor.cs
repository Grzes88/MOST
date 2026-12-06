using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;
using SkiaSharp;

namespace Most.Infrastructure.Media;

/// <summary>
/// <see cref="IImageProcessor"/> on SkiaSharp (MIT, Skia BSD-3-Clause). Steps: read at most
/// <see cref="MediaAsset.MaxFileBytes"/>, check the signature (JPEG, PNG, WebP), check the size in pixels from the
/// header before decoding anything (<see cref="MediaAsset.MaxPixels"/>), decode into sRGB (JPEG/WebP at a reduced
/// scale when the largest variant allows it), then draw every variant with the EXIF orientation applied and encode
/// it as WebP from raw pixels — nothing of the source metadata is carried over, and the output has no ICC profile.
/// </summary>
internal sealed class SkiaImageProcessor : IImageProcessor
{
    internal const string Jpeg = "image/jpeg";
    internal const string Png = "image/png";
    internal const string WebP = "image/webp";

    private const int WebPQuality = 82;

    // Linear filtering between mipmap levels: good quality for strong downscaling, no ringing.
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public async Task<ProcessedImage> ProcessAsync(Stream source, CancellationToken cancellationToken)
    {
        var bytes = await ReadLimitedAsync(source, cancellationToken);
        var contentType = DetectContentType(bytes)
                          ?? throw new DomainException(ContentErrors.MediaTypeUnsupported);

        return Process(bytes, contentType);
    }

    /// <summary>MIME type by file signature, or <c>null</c> for anything but JPEG, PNG and WebP.</summary>
    internal static string? DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes is [0xFF, 0xD8, 0xFF, ..])
        {
            return Jpeg;
        }

        if (bytes is [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..])
        {
            return Png;
        }

        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return WebP;
        }

        return null;
    }

    private static async Task<byte[]> ReadLimitedAsync(Stream source, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MediaAsset.MaxFileBytes)
            {
                throw TooLarge();
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.Length == 0
            ? throw new DomainException(ContentErrors.MediaFileRequired)
            : buffer.ToArray();
    }

    private static ProcessedImage Process(byte[] bytes, string contentType)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data) ?? throw new DomainException(ContentErrors.MediaInvalid);

        if (ToContentType(codec.EncodedFormat) != contentType)
        {
            throw new DomainException(ContentErrors.MediaInvalid);
        }

        // Only the header has been read so far: refuse decompression bombs before allocating pixels.
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > MediaAsset.MaxPixels)
        {
            throw new DomainException(ContentErrors.MediaTooManyPixels, new { MaxMegapixels = MediaAsset.MaxPixels / 1_000_000 });
        }

        var origin = codec.EncodedOrigin;
        var swapsAxes = SwapsAxes(origin);
        var width = swapsAxes ? info.Height : info.Width;
        var height = swapsAxes ? info.Width : info.Height;
        var sizes = MediaAsset.VariantsFor(width, height);

        using var decoded = Decode(codec, swapsAxes, sizes[^1].Width);
        using var image = SKImage.FromBitmap(decoded);

        var variants = sizes
            .Select(size => new ProcessedImageVariant(size.Width, size.Height, Encode(image, origin, size)))
            .ToList();

        return new ProcessedImage(contentType, width, height, bytes.LongLength, variants);
    }

    /// <summary>
    /// Decodes into premultiplied RGBA in sRGB. JPEG and WebP decoders can scale down while decoding; the smallest
    /// scale that still covers the largest variant is used (less memory and work for big photos).
    /// </summary>
    private static SKBitmap Decode(SKCodec codec, bool swapsAxes, int largestVariantWidth)
    {
        var size = codec.Info.Size;
        var orientedWidth = swapsAxes ? size.Height : size.Width;
        var scale = Math.Min(1f, (float)largestVariantWidth / orientedWidth);
        var scaled = codec.GetScaledDimensions(scale);
        var scaledOrientedWidth = swapsAxes ? scaled.Height : scaled.Width;
        if (scaled.Width <= 0 || scaled.Height <= 0 || scaledOrientedWidth < largestVariantWidth)
        {
            scaled = size;
        }

        var target = new SKImageInfo(scaled.Width, scaled.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        var bitmap = new SKBitmap(target);
        try
        {
            var result = codec.GetPixels(target, bitmap.GetPixels());
            return result == SKCodecResult.Success
                ? bitmap
                : throw new DomainException(ContentErrors.MediaInvalid);
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static ReadOnlyMemory<byte> Encode(SKImage image, SKEncodedOrigin origin, MediaVariantSize size)
    {
        // No color space on the output: pixels are already sRGB, and the encoder then writes no ICC profile.
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);

            var orientedWidth = SwapsAxes(origin) ? image.Height : image.Width;
            var orientedHeight = SwapsAxes(origin) ? image.Width : image.Height;
            var scale = SKMatrix.CreateScale((float)size.Width / orientedWidth, (float)size.Height / orientedHeight);
            canvas.SetMatrix(SKMatrix.Concat(scale, Orientation(origin, image.Width, image.Height)));
            canvas.DrawImage(image, 0, 0, Sampling);
        }

        using var pixmap = bitmap.PeekPixels();
        using var webp = pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, WebPQuality))
                         ?? throw new InvalidOperationException("WebP encoding failed.");

        return webp.ToArray();
    }

    /// <summary>EXIF orientations 5–8 store the image rotated by 90°: width and height swap.</summary>
    private static bool SwapsAxes(SKEncodedOrigin origin)
        => origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    /// <summary>
    /// Maps stored pixels (<paramref name="width"/> × <paramref name="height"/>) to the upright image, per EXIF
    /// orientation: x' = ScaleX·x + SkewX·y + TransX, y' = SkewY·x + ScaleY·y + TransY.
    /// </summary>
    private static SKMatrix Orientation(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),       // mirrored horizontally
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1), // rotated 180°
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),     // mirrored vertically
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),              // transposed
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),       // rotate 90° clockwise
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1), // transverse
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),      // rotate 90° counter-clockwise
        _ => SKMatrix.Identity
    };

    private static string? ToContentType(SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => Jpeg,
        SKEncodedImageFormat.Png => Png,
        SKEncodedImageFormat.Webp => WebP,
        _ => null
    };

    private static DomainException TooLarge()
        => new(ContentErrors.MediaTooLarge, new { MaxMegabytes = MediaAsset.MaxFileBytes / (1024 * 1024) });
}
