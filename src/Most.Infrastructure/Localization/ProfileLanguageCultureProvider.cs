using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Localization;

/// <summary>
/// The signed-in user's preferred language (from the execution context, i.e. the database) wins over
/// Accept-Language. Needs to run after <c>ExecutionContextMiddleware</c>.
/// </summary>
internal sealed class ProfileLanguageCultureProvider(LanguageOptions options) : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var context = httpContext.RequestServices?.GetService<IExecutionContext>();
        var language = context is { HasActor: true } ? context.PreferredLanguage : null;

        var supported = language is null
            ? null
            : options.SupportedCultures.FirstOrDefault(c => string.Equals(c, language, StringComparison.OrdinalIgnoreCase));

        return supported is null
            ? NullProviderCultureResult
            : Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(supported));
    }
}
