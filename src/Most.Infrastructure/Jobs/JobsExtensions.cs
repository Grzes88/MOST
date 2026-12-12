using Hangfire;
using Hangfire.AspNetCore;
using Hangfire.PostgreSql;
using Hangfire.PostgreSql.Factories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Jobs;

/// <summary>
/// Hangfire in the application database, in its own schema (<c>hangfire</c>; created by Hangfire on first start with
/// the API's database user, docs/deploy.md). No dashboard: it is never mapped.
/// </summary>
internal static class JobsExtensions
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<BackgroundJobsOptions>()
            .Bind(configuration.GetSection(BackgroundJobsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Registered before AddHangfire, which otherwise falls back to the static JobStorage.Current and
        // JobActivator.Current: this host's storage and DI scopes, never another host's (e.g. in tests).
        services.AddSingleton<JobStorage>(sp =>
        {
            var jobs = sp.GetRequiredService<IOptions<BackgroundJobsOptions>>().Value;
            var connectionString = sp.GetRequiredService<IOptions<PostgresOptions>>().Value.ConnectionString;
            var options = new PostgreSqlStorageOptions
            {
                SchemaName = jobs.Schema,
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = jobs.PollInterval
            };

            return new PostgreSqlStorage(new NpgsqlConnectionFactory(connectionString, options), options);
        });
        services.AddSingleton<JobActivator>(sp => new AspNetCoreJobActivator(sp.GetRequiredService<IServiceScopeFactory>()));

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings());

        services.AddHangfireServer((sp, server) =>
        {
            var jobs = sp.GetRequiredService<IOptions<BackgroundJobsOptions>>().Value;
            server.WorkerCount = jobs.WorkerCount;
            server.Queues = JobQueues.All;
            server.SchedulePollingInterval = jobs.PollInterval;
        });

        // The server only where it is enabled (BackgroundJobsOptions.ServerEnabled), read when the host starts.
        var server = services.Last(d => d.ServiceType == typeof(IHostedService));
        services.Remove(server);
        services.AddSingleton<IHostedService>(sp => new OptionalHostedService(
            () => sp.GetRequiredService<IOptions<BackgroundJobsOptions>>().Value.ServerEnabled,
            () => (IHostedService)(server.ImplementationFactory?.Invoke(sp)
                ?? ActivatorUtilities.CreateInstance(sp, server.ImplementationType
                    ?? throw new InvalidOperationException("Unexpected registration of the Hangfire server.")))));

        return services;
    }
}
