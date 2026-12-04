using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Most.IntegrationTests.Hosting;

/// <summary>
/// Outside development plain HTTP is redirected to HTTPS, except the health probes (Container Apps calls them over
/// HTTP inside the environment). Behind the ingress the original scheme comes from X-Forwarded-Proto.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class HttpsRedirectionTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PlainHttp_IsRedirectedToHttps()
    {
        await using var api = WithHttpsPort();
        using var client = HttpClientWithoutRedirects(api);

        using var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
        response.Headers.Location.ShouldBe(new Uri("https://localhost/api/health"));
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthProbes_OverPlainHttp_AreNotRedirected(string path)
    {
        await using var api = WithHttpsPort();
        using var client = HttpClientWithoutRedirects(api);

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task HttpsAtTheIngress_IsNotRedirected()
    {
        await using var api = WithHttpsPort(("ForwardedHeaders:Enabled", "true"));
        using var client = HttpClientWithoutRedirects(api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/health", UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", "203.0.113.60");
        request.Headers.Add("X-Forwarded-Proto", "https");

        using var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private WebApplicationFactory<Program> WithHttpsPort(params (string Key, string Value)[] extra)
        => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config =>
            {
                var settings = new Dictionary<string, string?> { ["HttpsRedirection:HttpsPort"] = "443" };
                foreach (var (key, value) in extra)
                {
                    settings[key] = value;
                }

                config.AddInMemoryCollection(settings);
            }));

    private static HttpClient HttpClientWithoutRedirects(WebApplicationFactory<Program> api)
        => api.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });
}
