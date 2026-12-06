namespace Most.Core.Entities.Content;

/// <summary>Size of one stored WebP variant of a <see cref="MediaAsset"/>; the file is named <c>{Width}.webp</c>.</summary>
public sealed record MediaVariantSize(int Width, int Height);
