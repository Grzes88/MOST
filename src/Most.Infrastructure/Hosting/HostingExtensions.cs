using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Hosting;

/// <summary>
/// Running behind the cloud ingress (spec 003b): forwarded headers, HTTPS, CORS for the panel and health endpoints.
/// </summary>
internal static class HostingExtensions
{
    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";
    public const string ReadyTag = "ready";

    private static readonly string[] CorsMethods = ["GET", "POST", "PUT", "DELETE"];

    // What the panel sends (web/admin/src/api/session.ts).
    private static readonly string[] CorsHeaders = ["Authorization", "Content-Type", "Accept-Language"];

    public static IServiceCollection AddHosting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReverseProxyOptions>().Bind(configuration.GetSection(ReverseProxyOptions.SectionName));
        services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // The ingress appends the address it sees as the last entry; with a limit of 1 only that entry is used,
            // so anything a client puts in front of it is ignored.
            forwarded.ForwardLimit = 1;
            // The ingress address is not fixed; trust is decided by ForwardedHeaders:Enabled instead.
            forwarded.KnownIPNetworks.Clear();
            forwarded.KnownProxies.Clear();
        });

        // Unset (development, tests): the middleware finds no HTTPS port and does not redirect.
        services.Configure<HttpsRedirectionOptions>(configuration.GetSection("HttpsRedirection"));

        services.AddOptions<PanelCorsOptions>().Bind(configuration.GetSection(PanelCorsOptions.SectionName));
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<PanelCorsOptions>>((cors, panel) =>
        {
            if (panel.Value.AllowedOrigins.Length == 0)
            {
                return;
            }

            cors.AddDefaultPolicy(policy => policy
                .WithOrigins(panel.Value.AllowedOrigins)
                .AllowCredentials()
                .WithMethods(CorsMethods)
                .WithHeaders(CorsHeaders)
                // Fewer preflights; each one may wake a replica scaled to zero.
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10)));
        });

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag]);

        return services;
    }

    /// <summary>First in the pipeline: everything after it (logs, rate limits, HTTPS) sees the client, not the proxy.</summary>
    public static WebApplication UseForwardedHeadersIfEnabled(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value.Enabled)
        {
            app.UseForwardedHeaders();
        }

        return app;
    }

    /// <summary>
    /// Outside development: HSTS and a redirect to HTTPS (TLS ends at the ingress, the scheme comes from
    /// X-Forwarded-Proto). Health probes call the container over plain HTTP, so they are never redirected.
    /// </summary>
    public static WebApplication UseHttps(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            return app;
        }

        app.UseHsts();
        app.UseWhen(
            context => !context.Request.Path.StartsWithSegments("/health"),
            branch => branch.UseHttpsRedirection());

        return app;
    }

    /// <summary>
    /// After routing and before authentication, so preflight requests are answered without a token. Always in the
    /// pipeline: endpoints with <c>[DisableCors]</c> (Delivery) need the middleware even when no origin is configured;
    /// without origins there is no default policy, so no response gets CORS headers.
    /// </summary>
    public static WebApplication UseCorsIfConfigured(this WebApplication app)
    {
        app.UseCors();
        return app;
    }

    /// <summary>Public probe endpoints: plain-text status only, no details, no rate limit.</summary>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous()
            .DisableRateLimiting();

        endpoints.MapHealthChecks(ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) })
            .AllowAnonymous()
            .DisableRateLimiting();

        return endpoints;
    }
}
