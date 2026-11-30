using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Localization;

internal static class LocalizationExtensions
{
    public static IServiceCollection AddMessageLocalization(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LanguageOptions>()
            .Bind(configuration.GetSection(LanguageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<RequestLocalizationOptions>()
            .Configure<IOptions<LanguageOptions>>((localization, languages) =>
            {
                var options = languages.Value;
                var cultures = options.SupportedCultures.Select(CultureInfo.GetCultureInfo).ToList();

                localization.DefaultRequestCulture = new RequestCulture(options.DefaultCulture);
                localization.SupportedCultures = cultures;
                localization.SupportedUICultures = cultures;
                localization.ApplyCurrentCultureToResponseHeaders = true;
                // Order: user profile, Accept-Language, workspace default; otherwise DefaultRequestCulture.
                localization.RequestCultureProviders =
                [
                    new ProfileLanguageCultureProvider(options),
                    new AcceptLanguageCultureProvider(options),
                    new WorkspaceLanguageCultureProvider(options)
                ];
            });

        services.AddSingleton<IMessageLocalizer, MessageLocalizer>();
        services.AddSingleton<ISupportedLanguages, SupportedLanguages>();
        services.AddSingleton<RequestCultureResolver>();

        return services;
    }
}
