using Microsoft.Extensions.Options;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Localization;

internal sealed class SupportedLanguages(IOptions<LanguageOptions> options) : ISupportedLanguages
{
    public string DefaultLanguage => options.Value.DefaultCulture;

    public bool IsSupported(string language)
        => options.Value.SupportedCultures.Contains(language.Trim(), StringComparer.OrdinalIgnoreCase);
}
