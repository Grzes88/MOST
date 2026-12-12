using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Most.IntegrationTests.Hosting;

/// <summary>Probe endpoints of the Container App: anonymous, without details, readiness depends on the database.</summary>
[Collection(ApiCollection.Name)]
public sealed class HealthEndpointTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_IsAnonymous_AndHealthy(string path)
    {
        // Plain HTTP and no token, like the Container Apps probes.
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Health_WithoutDatabase_LiveIsHealthy_ReadyIsUnavailableWithoutDetails()
    {
        await using var noDatabase = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // Nothing listens on port 1; nothing may touch the database at startup either.
                ["Postgres:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=most;Username=most;Password=most;Timeout=2",
                ["Database:MigrateOnStartup"] = "false",
                ["Bootstrap:Operator:Email"] = "",
                ["BackgroundJobs:ServerEnabled"] = "false"
            })));
        using var client = noDatabase.CreateClient();

        using var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), Ct);
        using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), Ct);

        live.StatusCode.ShouldBe(HttpStatusCode.OK);
        ready.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ready.Content.ReadAsStringAsync(Ct)).ShouldBe("Unhealthy");
    }

    [Fact]
    public async Task Health_IsNotRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:SignIn:PermitLimit"] = "1",
                ["RateLimiting:Refresh:PermitLimit"] = "1"
            })));
        using var client = limited.CreateClient();

        for (var probe = 0; probe < 5; probe++)
        {
            using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }
}
