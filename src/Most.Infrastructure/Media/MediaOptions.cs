using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Media;

/// <summary>
/// Media storage (spec 005). In Azure the API writes with its managed identity (<see cref="BlobServiceUri"/> and
/// <see cref="ManagedIdentityClientId"/>, set by infra/main.bicep); locally a connection string to Azurite.
/// Account keys are never used in Azure (shared key access is disabled on the account).
/// </summary>
public sealed class MediaOptions : IValidatableObject
{
    public const string SectionName = "Media";

    /// <summary>Local development and tests only (Azurite).</summary>
    public string? ConnectionString { get; init; }

    /// <summary>Blob service endpoint of the media account, e.g. <c>https://stmedia….blob.core.windows.net/</c>.</summary>
    public Uri? BlobServiceUri { get; init; }

    /// <summary>Client id of the user-assigned identity (<c>id-most-api</c>); empty = <c>DefaultAzureCredential</c>.</summary>
    public string? ManagedIdentityClientId { get; init; }

    [Required(AllowEmptyStrings = false)]
    public string ContainerName { get; init; } = "media";

    /// <summary>Public address of the container that API responses use for image URLs, e.g. <c>https://stmedia….blob.core.windows.net/media</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    [Url]
    public string PublicBaseUrl { get; init; } = string.Empty;

    /// <summary>Creates the container (public read of single blobs) at startup; local development and tests only — in Azure Bicep creates it.</summary>
    public bool CreateContainerOnStartup { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(ConnectionString) && BlobServiceUri is null)
        {
            yield return new ValidationResult(
                "Set Media:BlobServiceUri (Azure) or Media:ConnectionString (Azurite).",
                [nameof(BlobServiceUri), nameof(ConnectionString)]);
        }
    }
}
