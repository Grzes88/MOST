using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Logging;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Integrations.SiteRebuild;

internal static class SiteRebuildExtensions
{
    public static IServiceCollection AddSiteRebuild(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SiteRebuildOptions>()
            .Bind(configuration.GetSection(SiteRebuildOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<ISiteRebuildTrigger, SiteRebuildTrigger>();
        services.AddScoped<SiteRebuildJob>();
        services.AddHttpClient<GitHubWorkflowClient>((sp, http) =>
            {
                http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<SiteRebuildOptions>>().Value.ApiBaseUrl);
                http.DefaultRequestHeaders.UserAgent.ParseAdd("MOST-API");
                http.Timeout = TimeSpan.FromSeconds(30);
            })
            // Never write header values (the token) to logs, whatever the log level.
            .RedactLoggedHeaders(_ => true);

        return services;
    }
}
