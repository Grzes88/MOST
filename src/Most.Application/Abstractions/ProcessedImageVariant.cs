namespace Most.Application.Abstractions;

/// <summary>One encoded WebP variant of an uploaded image, without metadata.</summary>
public sealed record ProcessedImageVariant(int Width, int Height, ReadOnlyMemory<byte> Content);
