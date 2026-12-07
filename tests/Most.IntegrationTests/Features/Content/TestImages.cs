using SkiaSharp;

namespace Most.IntegrationTests.Features.Content;

/// <summary>Images generated for the tests (no binary fixtures in the repository).</summary>
internal static class TestImages
{
    /// <summary>A PNG of the given size: a red rectangle on a transparent background.</summary>
    public static byte[] Png(int width = 600, int height = 400)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 2f, paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
