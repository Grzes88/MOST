using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Most.Infrastructure.Context;

namespace Most.Infrastructure.Localization;

/// <summary>
/// The current workspace's default language, after the user's profile and Accept-Language.
/// In the admin panel Accept-Language is almost always sent, so it usually wins; the workspace language
/// matters where there is no browser (e-mails, reports, background jobs) and for clients without the header.
/// Needs to run after <c>WorkspaceContextMiddleware</c>.
/// </summary>
internal sealed class WorkspaceLanguageCultureProvider(LanguageOptions options) : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var language = httpContext.RequestServices?.GetService<ExecutionContextAccessor>()?.WorkspaceLanguage;

        var supported = language is null
            ? null
            : options.SupportedCultures.FirstOrDefault(c => string.Equals(c, language, StringComparison.OrdinalIgnoreCase));

        return supported is null
            ? NullProviderCultureResult
            : Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(supported));
    }
}
