using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Hosting;

/// <summary>Behind the Container Apps ingress the sign-in limit counts the client from X-Forwarded-For, not the proxy.</summary>
[Collection(ApiCollection.Name)]
public sealed class ForwardedHeadersTests(MostApiFactory factory)
{
    private const int Limit = 2;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SignInLimit_IsCountedPerForwardedClientAddress()
    {
        await using var proxied = Limited(forwardedHeaders: true);
        using var client = proxied.CreateHttpsClient();

        await UseUpLimitAsync(client, "203.0.113.10");

        using var limited = await SignInAsync(client, "203.0.113.10");
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        // Another client behind the same proxy has its own limit.
        using var other = await SignInAsync(client, "203.0.113.20");
        other.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignInLimit_IgnoresAddressesTheClientAddsInFront()
    {
        await using var proxied = Limited(forwardedHeaders: true);
        using var client = proxied.CreateHttpsClient();

        await UseUpLimitAsync(client, "203.0.113.30");

        // The client prepends a fake address; the ingress appends the real one, which is the one counted.
        using var spoofed = await SignInAsync(client, "198.51.100.1, 203.0.113.30");
        spoofed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await spoofed.Content.ReadFromJsonAsync<ErrorResponse>(TestJson.Options, Ct))!.Code.ShouldBe(CommonErrors.TooManyRequests);
    }

    [Fact]
    public async Task SignInLimit_IgnoresForwardedHeader_WhenDisabled()
    {
        await using var direct = Limited(forwardedHeaders: false);
        using var client = direct.CreateHttpsClient();

        await UseUpLimitAsync(client, "203.0.113.40");

        // Without trust in the proxy every request counts as the same connection, whatever the header says.
        using var other = await SignInAsync(client, "203.0.113.50");
        other.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private WebApplicationFactory<Program> Limited(bool forwardedHeaders)
        => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:Enabled"] = forwardedHeaders ? "true" : "false",
                ["RateLimiting:SignIn:PermitLimit"] = Limit.ToString(System.Globalization.CultureInfo.InvariantCulture)
            })));

    private static async Task UseUpLimitAsync(HttpClient client, string forwardedFor)
    {
        for (var attempt = 0; attempt < Limit; attempt++)
        {
            using var allowed = await SignInAsync(client, forwardedFor);
            allowed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/account/sign-in", UriKind.Relative))
        {
            Content = JsonContent.Create(new { email = "nobody@example.com", password = "Wrong-Password-1" })
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        return client.SendAsync(request, Ct);
    }
}
