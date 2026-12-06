using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace Most.UnitTests.Infrastructure;

/// <summary>
/// Images generated in the tests (no binary fixtures): encoded with SkiaSharp, EXIF segments built by hand.
/// </summary>
internal static class ImageFixtures
{
    /// <summary>Text stored in the EXIF of <see cref="JpegWithExif"/>, to look for in the output.</summary>
    public const string ExifDescription = "MOST-EXIF-GPS-TEST";

    /// <summary>Left half red, right half blue, on an opaque or transparent background.</summary>
    public static byte[] Encode(int width, int height, SKEncodedImageFormat format, bool transparentBorder = false)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(transparentBorder ? SKColors.Transparent : SKColors.White);
            var inset = transparentBorder ? Math.Min(width, height) / 4f : 0;
            using var red = new SKPaint { Color = SKColors.Red };
            using var blue = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(new SKRect(inset, inset, width / 2f, height - inset), red);
            canvas.DrawRect(new SKRect(width / 2f, inset, width - inset, height - inset), blue);
        }

        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>
    /// A JPEG with an EXIF segment holding <paramref name="orientation"/>, an image description and GPS coordinates
    /// (52°13'30" N), like a photo straight from a phone.
    /// </summary>
    public static byte[] JpegWithExif(int width, int height, ushort orientation)
    {
        var jpeg = Encode(width, height, SKEncodedImageFormat.Jpeg);
        var exif = ExifSegment(orientation);

        // Right after the SOI marker (FF D8).
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    /// <summary>
    /// A valid PNG header claiming <paramref name="width"/> × <paramref name="height"/> pixels with almost no data:
    /// a decompression bomb from the point of view of a decoder that trusts the header.
    /// </summary>
    public static byte[] PngHeaderOnly(int width, int height)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA

        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        WritePngChunk(png, "IHDR", ihdr);
        WritePngChunk(png, "IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]);
        WritePngChunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>FourCC codes of the RIFF chunks of a WebP file (e.g. VP8, VP8X, ALPH, EXIF, XMP, ICCP).</summary>
    public static IReadOnlyList<string> WebPChunks(ReadOnlySpan<byte> webp)
    {
        Encoding.ASCII.GetString(webp[..4]).ShouldBe("RIFF");
        Encoding.ASCII.GetString(webp[8..12]).ShouldBe("WEBP");

        var chunks = new List<string>();
        var offset = 12;
        while (offset + 8 <= webp.Length)
        {
            chunks.Add(Encoding.ASCII.GetString(webp.Slice(offset, 4)).TrimEnd());
            var size = BinaryPrimitives.ReadInt32LittleEndian(webp.Slice(offset + 4, 4));
            offset += 8 + size + (size % 2);
        }

        return chunks;
    }

    public static bool Contains(ReadOnlySpan<byte> bytes, string text)
        => bytes.IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;

    private static byte[] ExifSegment(ushort orientation)
    {
        // Big-endian TIFF: IFD0 (ImageDescription, Orientation, GPS IFD pointer) at 8, then its data.
        var description = Encoding.ASCII.GetBytes(ExifDescription + "\0");
        const int ifd0 = 8;
        const int ifd0Size = 2 + (3 * 12) + 4;
        var descriptionOffset = ifd0 + ifd0Size;
        var gpsIfd = descriptionOffset + description.Length;
        const int gpsIfdSize = 2 + (2 * 12) + 4;
        var latitudeOffset = gpsIfd + gpsIfdSize;
        var tiff = new byte[latitudeOffset + 24];

        "MM"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(2), 42);
        BinaryPrimitives.WriteInt32BigEndian(tiff.AsSpan(4), ifd0);

        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(ifd0), 3);
        WriteEntry(tiff, ifd0 + 2, 0x010E, 2, description.Length, descriptionOffset); // ImageDescription, ASCII
        WriteEntry(tiff, ifd0 + 14, 0x0112, 3, 1, orientation << 16);                // Orientation, SHORT (left-aligned)
        WriteEntry(tiff, ifd0 + 26, 0x8825, 4, 1, gpsIfd);                            // GPS IFD pointer, LONG
        description.CopyTo(tiff, descriptionOffset);

        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(gpsIfd), 2);
        WriteEntry(tiff, gpsIfd + 2, 0x0001, 2, 2, 'N' << 24);                        // GPSLatitudeRef "N\0"
        WriteEntry(tiff, gpsIfd + 14, 0x0002, 5, 3, latitudeOffset);                 // GPSLatitude, 3 RATIONAL
        uint[] latitude = [52, 1, 13, 1, 3000, 100];
        for (var i = 0; i < latitude.Length; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(latitudeOffset + (i * 4)), latitude[i]);
        }

        var segment = new byte[2 + 2 + 6 + tiff.Length];
        segment[0] = 0xFF;
        segment[1] = 0xE1; // APP1
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(2 + 6 + tiff.Length));
        "Exif\0\0"u8.CopyTo(segment.AsSpan(4));
        tiff.CopyTo(segment, 10);
        return segment;
    }

    private static void WriteEntry(byte[] tiff, int offset, ushort tag, ushort type, int count, int value)
    {
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(offset), tag);
        BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(offset + 2), type);
        BinaryPrimitives.WriteInt32BigEndian(tiff.AsSpan(offset + 4), count);
        BinaryPrimitives.WriteInt32BigEndian(tiff.AsSpan(offset + 8), value);
    }

    private static void WritePngChunk(Stream png, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        png.Write(length);
        png.Write(typeBytes);
        png.Write(data);

        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32([.. typeBytes, .. data]));
        png.Write(crc);
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
