using System.Net;
using System.Net.Http.Json;
using Most.Application.Features.Platform.Health.Models;
using Most.Application.Features.Platform.Health.Queries;

namespace Most.IntegrationTests.Features.Platform;

[Collection(ApiCollection.Name)]
public sealed class GetHealthTests(MostApiFactory factory)
{
    [Fact]
    public async Task GetHealth_ReturnsOkWithDatabaseStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative), ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var health = await response.Content.ReadFromJsonAsync<HealthDto>(ct);
        health.ShouldNotBeNull();
        health.Name.ShouldBe("MOST");
        health.Version.ShouldNotBeNullOrWhiteSpace();
        health.Database.ShouldBe(GetHealth.DatabaseOk);
    }
}
