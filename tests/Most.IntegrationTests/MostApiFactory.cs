using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Most.IntegrationTests;

/// <summary>
/// Hosts the API in memory against a real PostgreSQL instance started with Testcontainers.
/// Also exposes the test-only endpoints from this assembly (see <c>TestEndpoints/</c>).
/// </summary>
public sealed class MostApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string BootstrapOperatorEmail = "operator@most.test";
    public const string BootstrapOperatorPassword = "Operator-Password-1";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Postgres:ConnectionString"] = _postgres.GetConnectionString(),
            ["Database:MigrateOnStartup"] = "true",
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789",
            // Many tests sign in from the same (unknown) client address; the limit itself is tested separately.
            ["RateLimiting:SignIn:PermitLimit"] = "10000",
            ["RateLimiting:Refresh:PermitLimit"] = "10000",
            ["RateLimiting:ChangePassword:PermitLimit"] = "10000",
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
        });
    }
}
