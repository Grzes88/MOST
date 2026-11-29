using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;

namespace Most.Infrastructure.Localization;

/// <summary>
/// Picks the language from <c>Accept-Language</c>: exact culture (<c>de-DE</c>) → base language (<c>de</c>)
/// → fallback language for unsupported ones. Without the header it returns nothing, so the default applies.
/// </summary>
internal sealed class AcceptLanguageCultureProvider(LanguageOptions options) : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var requested = httpContext.Request.GetTypedHeaders().AcceptLanguage;

        if (requested.Count == 0)
        {
            return NullProviderCultureResult;
        }

        var culture = requested
            .Where(l => l.Quality is not 0)
            .OrderByDescending(l => l.Quality ?? 1)
            .Select(l => Match(l.Value.Value))
            .FirstOrDefault(c => c is not null)
            ?? options.FallbackCulture;

        return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(culture));
    }

    private string? Match(string? language)
    {
        if (string.IsNullOrWhiteSpace(language) || language == "*")
        {
            return null;
        }

        var exact = options.SupportedCultures.FirstOrDefault(c => string.Equals(c, language, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var separator = language.IndexOf('-', StringComparison.Ordinal);
        var baseLanguage = separator > 0 ? language[..separator] : language;

        return options.SupportedCultures.FirstOrDefault(c => string.Equals(c, baseLanguage, StringComparison.OrdinalIgnoreCase));
    }
}
