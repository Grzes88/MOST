namespace Most.Application.Abstractions;

/// <summary>
/// Files of media assets in the public media container: <c>{blobPath}/{width}.webp</c>. A file at an address
/// never changes (it is written once and served as immutable), so a new image always gets a new asset id.
/// </summary>
public interface IMediaStorage
{
    /// <summary>Public address of the media container, without a trailing slash; variant URLs are built from it.</summary>
    string PublicBaseUrl { get; }

    Task SaveVariantsAsync(string blobPath, IReadOnlyList<ProcessedImageVariant> variants, CancellationToken cancellationToken);

    /// <summary>Deletes the variant files of the given widths; files already gone are skipped.</summary>
    Task DeleteVariantsAsync(string blobPath, IEnumerable<int> widths, CancellationToken cancellationToken);
}
