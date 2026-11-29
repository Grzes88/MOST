using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Localization;

public sealed class LanguageOptions : IValidatableObject
{
    public const string SectionName = "Localization";

    /// <summary>Languages with translations, e.g. <c>["pl", "en"]</c>. Adding a language = config + resource files.</summary>
    [MinLength(1)]
    public string[] SupportedCultures { get; init; } = [];

    /// <summary>Used when the client sends no language at all.</summary>
    [Required(AllowEmptyStrings = false)]
    public string DefaultCulture { get; init; } = string.Empty;

    /// <summary>Used when the client asks only for languages that are not supported.</summary>
    [Required(AllowEmptyStrings = false)]
    public string FallbackCulture { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!SupportedCultures.Contains(DefaultCulture, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                $"{nameof(DefaultCulture)} must be one of {nameof(SupportedCultures)}.",
                [nameof(DefaultCulture)]);
        }

        if (!SupportedCultures.Contains(FallbackCulture, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                $"{nameof(FallbackCulture)} must be one of {nameof(SupportedCultures)}.",
                [nameof(FallbackCulture)]);
        }
    }
}
