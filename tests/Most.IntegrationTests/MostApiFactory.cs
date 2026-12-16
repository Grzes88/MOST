using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.IntegrationTests.Fakes;
using Serilog.Core;
using Testcontainers.Azurite;
using Testcontainers.PostgreSql;

namespace Most.IntegrationTests;

/// <summary>
/// Hosts the API in memory against a real PostgreSQL instance and Azurite (media) started with Testcontainers.
/// Also exposes the test-only endpoints from this assembly (see <c>TestEndpoints/</c>).
/// </summary>
public sealed class MostApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string BootstrapOperatorEmail = "operator@most.test";
    public const string BootstrapOperatorPassword = "Operator-Password-1";

    public const string MediaContainerName = "media";

    /// <summary>The API's clock; move it with <see cref="TestClock.Advance"/>.</summary>
    public TestClock Clock { get; } = new();

    /// <summary>Rebuild requests of the commands (the real trigger is tested in <c>SiteRebuildJobTests</c>).</summary>
    public RecordingSiteRebuildTrigger Rebuilds { get; } = new();

    /// <summary>Every log event of this host.</summary>
    public CapturingLogSink Logs { get; } = new();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    // Same version as docker-compose.yml; newer Storage SDK API versions are accepted.
    private readonly AzuriteContainer _azurite = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.38.0")
        .WithInMemoryPersistence()
        .WithCommand("--skipApiVersionCheck")
        .Build();

    /// <summary>Connection string of the Azurite instance, for checking stored media files.</summary>
    public string MediaConnectionString => _azurite.GetConnectionString();

    public async ValueTask InitializeAsync() => await Task.WhenAll(_postgres.StartAsync(), _azurite.StartAsync());

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _azurite.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Postgres:ConnectionString"] = _postgres.GetConnectionString(),
            ["Database:MigrateOnStartup"] = "true",
            ["Media:ConnectionString"] = _azurite.GetConnectionString(),
            ["Media:ContainerName"] = MediaContainerName,
            ["Media:PublicBaseUrl"] = $"{_azurite.GetBlobEndpoint().TrimEnd('/')}/{MediaContainerName}",
            ["Media:CreateContainerOnStartup"] = "true",
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789",
            // Many tests sign in from the same (unknown) client address; the limit itself is tested separately.
            ["RateLimiting:SignIn:PermitLimit"] = "10000",
            ["RateLimiting:Refresh:PermitLimit"] = "10000",
            ["RateLimiting:ChangePassword:PermitLimit"] = "10000",
            ["RateLimiting:Delivery:PermitLimit"] = "10000",
            ["Bootstrap:Operator:Email"] = BootstrapOperatorEmail,
            ["Bootstrap:Operator:DisplayName"] = "Test Operator",
            ["Bootstrap:Operator:Password"] = BootstrapOperatorPassword
        }));

        builder.ConfigureTestServices(services =>
        {
            var testAssembly = typeof(MostApiFactory).Assembly;

            services.AddControllers().AddApplicationPart(testAssembly);
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(testAssembly));
            services.AddValidatorsFromAssembly(testAssembly, includeInternalTypes: true);
            services.AddSingleton<TimeProvider>(Clock);
            services.AddScoped<ISiteRebuildTrigger>(_ => Rebuilds);
            services.AddSingleton<ILogEventSink>(Logs);
        });
    }
}
