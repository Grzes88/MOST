using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace Most.Infrastructure.Localization;

/// <summary>
/// Sets the current culture for writing an error response. Uses the culture request localization chose;
/// when the error happened before that middleware ran, asks the same providers (then the default).
/// Needed because a culture set by an inner middleware does not flow back out to the exception middleware.
/// </summary>
internal sealed class RequestCultureResolver(IOptions<RequestLocalizationOptions> options)
{
    /// <summary>
    /// Returns the culture to use. The caller must assign it to <see cref="CultureInfo.CurrentUICulture"/> itself:
    /// a culture set inside an async method does not flow back to its caller.
    /// </summary>
    public async Task<CultureInfo> ResolveAsync(HttpContext context)
    {
        var localization = options.Value;
        return context.Features.Get<IRequestCultureFeature>()?.RequestCulture.UICulture
            ?? await FromProvidersAsync(context, localization)
            ?? localization.DefaultRequestCulture.UICulture;
    }

    public static void Apply(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    private static async Task<CultureInfo?> FromProvidersAsync(HttpContext context, RequestLocalizationOptions localization)
    {
        foreach (var provider in localization.RequestCultureProviders)
        {
            var result = await provider.DetermineProviderCultureResult(context);
            var name = result?.UICultures.FirstOrDefault().Value;
            var supported = localization.SupportedUICultures?
                .FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

            if (supported is not null)
            {
                return supported;
            }
        }

        return null;
    }
}
