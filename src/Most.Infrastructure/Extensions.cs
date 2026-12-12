using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Context;
using Most.Infrastructure.DAL;
using Most.Infrastructure.Exceptions;
using Most.Infrastructure.Hosting;
using Most.Infrastructure.Integrations.SiteRebuild;
using Most.Infrastructure.Jobs;
using Most.Infrastructure.Localization;
using Most.Infrastructure.Media;
using Serilog;
using Serilog.Events;

namespace Most.Infrastructure;

public static class Extensions
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSerilog((sp, logger) => logger
            .ReadFrom.Configuration(configuration)
            .ReadFrom.Services(sp)
            .Enrich.FromLogContext());

        services.AddSingleton(TimeProvider.System);
        services.AddMessageLocalization(configuration);

        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<PostgresOptions>()
            .Bind(configuration.GetSection(PostgresOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<MostDbContext>((sp, options) =>
            options
                .UseNpgsql(sp.GetRequiredService<IOptions<PostgresOptions>>().Value.ConnectionString)
                .UseSnakeCaseNamingConvention());
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<MostDbContext>());

        // Registered before other hosted services, so the schema exists when they start.
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddHostedService<DatabaseInitializer>();

        services.AddMedia(configuration);
        services.AddBackgroundJobs(configuration);
        services.AddSiteRebuild(configuration);

        services.AddAccounts();
        services.AddJwtAuthentication(configuration);
        services.AddExecutionContext();
        services.AddSignInRateLimiting(configuration);
        services.AddSingleton<ErrorResponseWriter>();
        services.AddHosting(configuration);

        // Enums as text in every JSON response and request (e.g. "Owner", not 1), for controllers and direct writes.
        services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(json =>
            json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(swagger =>
        {
            swagger.SwaggerDoc("v1", new OpenApiInfo { Title = "MOST API", Version = "v1" });
            swagger.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT access token."
            });
            swagger.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = []
            });
        });

        return services;
    }

    public static WebApplication UseInfrastructure(this WebApplication app)
    {
        // Before anything that reads the client address or scheme (logs, HTTPS redirect, rate limiter).
        app.UseForwardedHeadersIfEnabled();
        // Next, so every later failure becomes the standard error response (it resolves the language itself).
        app.UseMiddleware<ExceptionMiddleware>();
        app.UseSerilogRequestLogging(logging => logging.GetLevel = RequestLogLevel);
        app.UseHttps();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        // Explicit, so route values ({workspaceId}) are known to the middleware below.
        app.UseRouting();
        app.UseCorsIfConfigured();

        app.UseAuthentication();
        app.UseMiddleware<ExecutionContextMiddleware>();
        // Needs the actor; before authorization, which checks permissions in the workspace (spec 002c).
        app.UseMiddleware<WorkspaceContextMiddleware>();
        // After the execution context: the user's profile language comes before Accept-Language.
        app.UseRequestLocalization();
        app.UseRateLimiter();
        // Public Delivery API: anonymous reader and the workspace from the address. After the rate limiter,
        // so requests for unknown workspaces count towards the limit too.
        app.UseMiddleware<DeliveryContextMiddleware>();
        app.UseAuthorization();

        app.MapHealthEndpoints();

        return app;
    }

    // Probes call the health endpoints every few seconds; logging each would use up the daily log quota.
    private static LogEventLevel RequestLogLevel(HttpContext context, double elapsedMs, Exception? exception)
        => exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError
            ? LogEventLevel.Error
            : context.Request.Path.StartsWithSegments("/health")
                ? LogEventLevel.Debug
                : LogEventLevel.Information;
}
