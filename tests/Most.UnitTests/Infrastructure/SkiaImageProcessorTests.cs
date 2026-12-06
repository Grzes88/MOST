using System.Text;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;
using Most.Infrastructure.Media;
using SkiaSharp;
using static Most.UnitTests.Infrastructure.ImageFixtures;

namespace Most.UnitTests.Infrastructure;

public sealed class SkiaImageProcessorTests
{
    /// <summary>Chunks a plain WebP may have; EXIF, XMP and ICCP (metadata) must never appear.</summary>
    private static readonly string[] ImageChunks = ["VP8", "VP8L", "VP8X", "ALPH"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly SkiaImageProcessor _processor = new();

    [Fact]
    public async Task JpegWithGpsInExif_VariantsHaveNoMetadata()
    {
        var jpeg = JpegWithExif(1000, 600, orientation: 1);
        Contains(jpeg, ExifDescription).ShouldBeTrue();

        var image = await ProcessAsync(jpeg);

        image.ContentType.ShouldBe("image/jpeg");
        image.SizeBytes.ShouldBe(jpeg.LongLength);
        image.Variants.Select(v => v.Width).ShouldBe([400, 800, 1000]);
        foreach (var variant in image.Variants)
        {
            var bytes = variant.Content.Span;
            WebPChunks(bytes).ShouldAllBe(chunk => ImageChunks.Contains(chunk));
            Contains(bytes, ExifDescription).ShouldBeFalse();
            Contains(bytes, "Exif").ShouldBeFalse();

            // The variant is a valid WebP of the promised size.
            using var codec = SKCodec.Create(SKData.CreateCopy(bytes)).ShouldNotBeNull();
            codec.EncodedFormat.ShouldBe(SKEncodedImageFormat.Webp);
            (codec.Info.Width, codec.Info.Height).ShouldBe((variant.Width, variant.Height));
        }
    }

    [Fact]
    public async Task ExifOrientation_IsApplied()
    {
        // Stored 200 × 100 with the left half red; orientation 6 = rotate 90° clockwise for display.
        var image = await ProcessAsync(JpegWithExif(200, 100, orientation: 6));

        (image.Width, image.Height).ShouldBe((100, 200));
        var variant = image.Variants.ShouldHaveSingleItem();
        (variant.Width, variant.Height).ShouldBe((100, 200));

        using var bitmap = SKBitmap.Decode(variant.Content.ToArray());
        (bitmap.Width, bitmap.Height).ShouldBe((100, 200));
        ShouldBeMostly(bitmap.GetPixel(50, 30), SKColors.Red);   // stored left half → top
        ShouldBeMostly(bitmap.GetPixel(50, 170), SKColors.Blue); // stored right half → bottom
    }

    [Fact]
    public async Task PngWithTransparency_KeepsAlpha()
    {
        var image = await ProcessAsync(Encode(800, 400, SKEncodedImageFormat.Png, transparentBorder: true));

        image.ContentType.ShouldBe("image/png");
        image.Variants.Select(v => (v.Width, v.Height)).ShouldBe([(400, 200), (800, 400)]);

        using var bitmap = SKBitmap.Decode(image.Variants[0].Content.ToArray());
        bitmap.GetPixel(5, 5).Alpha.ShouldBe((byte)0);
        bitmap.GetPixel(150, 100).Alpha.ShouldBe((byte)255);
    }

    [Fact]
    public async Task SmallImage_IsNotUpscaled()
    {
        var image = await ProcessAsync(Encode(300, 200, SKEncodedImageFormat.Png));

        var variant = image.Variants.ShouldHaveSingleItem();
        (variant.Width, variant.Height).ShouldBe((300, 200));
    }

    [Fact]
    public async Task LargeImage_GetsAllVariants_NoneWiderThan1600()
    {
        var image = await ProcessAsync(Encode(2400, 1200, SKEncodedImageFormat.Jpeg));

        (image.Width, image.Height).ShouldBe((2400, 1200));
        image.Variants.Select(v => (v.Width, v.Height)).ShouldBe([(400, 200), (800, 400), (1600, 800)]);
    }

    [Fact]
    public async Task WebP_IsAccepted()
    {
        var image = await ProcessAsync(Encode(500, 500, SKEncodedImageFormat.Webp));

        image.ContentType.ShouldBe("image/webp");
        image.Variants.Select(v => v.Width).ShouldBe([400, 500]);
    }

    [Fact]
    public async Task TextFileNamedJpg_IsRefused()
    {
        // The name (zurek.jpg) never reaches the processor: only the content counts.
        var text = Encoding.UTF8.GetBytes("To nie jest zdjęcie, tylko tekst w pliku zurek.jpg.");

        (await Should.ThrowAsync<DomainException>(() => ProcessAsync(text))).Code.ShouldBe(ContentErrors.MediaTypeUnsupported);
    }

    [Fact]
    public async Task JpegSignatureWithGarbage_IsRefused()
        => (await Should.ThrowAsync<DomainException>(() => ProcessAsync([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]])))
            .Code.ShouldBe(ContentErrors.MediaInvalid);

    [Fact]
    public async Task FileOver10Megabytes_IsRefused()
    {
        var file = new byte[MediaAsset.MaxFileBytes + 1];
        Encode(10, 10, SKEncodedImageFormat.Png).CopyTo(file, 0);

        var exception = await Should.ThrowAsync<DomainException>(() => ProcessAsync(file));

        exception.Code.ShouldBe(ContentErrors.MediaTooLarge);
    }

    [Fact]
    public async Task TooManyPixels_IsRefusedBeforeDecoding()
    {
        // 8000 × 6000 = 48 MP declared in a file of a few dozen bytes.
        var bomb = PngHeaderOnly(8000, 6000);

        var exception = await Should.ThrowAsync<DomainException>(() => ProcessAsync(bomb));

        exception.Code.ShouldBe(ContentErrors.MediaTooManyPixels);
    }

    [Fact]
    public async Task EmptyFile_IsRefused()
        => (await Should.ThrowAsync<DomainException>(() => ProcessAsync([]))).Code.ShouldBe(ContentErrors.MediaFileRequired);

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xDB }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, null)] // GIF
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x41, 0x56, 0x45 }, null)] // WAV
    public void DetectContentType_BySignature(byte[] bytes, string? expected)
        => SkiaImageProcessor.DetectContentType(bytes).ShouldBe(expected);

    private async Task<ProcessedImage> ProcessAsync(byte[] file)
    {
        using var stream = new MemoryStream(file);
        return await _processor.ProcessAsync(stream, Ct);
    }

    private static void ShouldBeMostly(SKColor actual, SKColor expected)
    {
        Math.Abs(actual.Red - expected.Red).ShouldBeLessThan(40, $"{actual}");
        Math.Abs(actual.Green - expected.Green).ShouldBeLessThan(40, $"{actual}");
        Math.Abs(actual.Blue - expected.Blue).ShouldBeLessThan(40, $"{actual}");
    }
}
