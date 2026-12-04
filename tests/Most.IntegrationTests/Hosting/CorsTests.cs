using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Hosting;

/// <summary>The panel runs on its own host (same site): the API allows only its origin, with credentials.</summary>
[Collection(ApiCollection.Name)]
public sealed class CorsTests(MostApiFactory factory)
{
    private const string PanelOrigin = "https://panel.example.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Preflight_FromAllowedOrigin_AllowsCredentials()
    {
        await using var api = WithCors(PanelOrigin);
        using var client = api.CreateHttpsClient();

        using var response = await PreflightAsync(client, PanelOrigin, "authorization,content-type,accept-language");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Header(response, "Access-Control-Allow-Origin").ShouldBe(PanelOrigin);
        Header(response, "Access-Control-Allow-Credentials").ShouldBe("true");
        Header(response, "Access-Control-Allow-Methods")!.ShouldContain("POST");
        Header(response, "Access-Control-Allow-Headers")!.ToUpperInvariant().ShouldContain("AUTHORIZATION");
    }

    [Fact]
    public async Task Preflight_FromOtherOrigin_HasNoCorsHeaders()
    {
        await using var api = WithCors(PanelOrigin);
        using var client = api.CreateHttpsClient();

        using var response = await PreflightAsync(client, "https://evil.example.test", "content-type");

        Header(response, "Access-Control-Allow-Origin").ShouldBeNull();
        Header(response, "Access-Control-Allow-Credentials").ShouldBeNull();
    }

    [Fact]
    public async Task Request_WithoutConfiguredOrigins_HasNoCorsHeaders()
    {
        using var client = factory.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/health", UriKind.Relative));
        request.Headers.Add("Origin", PanelOrigin);

        using var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Header(response, "Access-Control-Allow-Origin").ShouldBeNull();
    }

    private WebApplicationFactory<Program> WithCors(string origin)
        => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = origin
            })));

    private static Task<HttpResponseMessage> PreflightAsync(HttpClient client, string origin, string headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, new Uri("/api/account/sign-in", UriKind.Relative));
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", headers);
        return client.SendAsync(request, Ct);
    }

    private static string? Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;
}
