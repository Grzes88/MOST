using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Auth;

/// <summary>
/// Delivery API settings (<c>Delivery</c> section). <see cref="BuildKey"/> is a secret (Key Vault
/// <c>Delivery--BuildKey</c>, GitHub environment <c>blog-production</c>); empty means no build key is accepted.
/// </summary>
public sealed class DeliveryOptions
{
    public const string SectionName = "Delivery";

    [MinLength(32)]
    public string? BuildKey { get; set; }
}
