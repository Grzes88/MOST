using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Most.Core.Errors;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>Delivery's own rate limit per client address (also behind the ingress) and no CORS.</summary>
[Collection(ApiCollection.Name)]
public sealed class DeliveryHostingTests(MostApiFactory factory)
{
    private const int Limit = 2;
    private const string PanelOrigin = "https://panel.example.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OverTheLimit_Gets429WithRetryAfter_AlsoForUnknownWorkspaces()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Żurek");
        await using var limited = WithSettings(("RateLimiting:Delivery:PermitLimit", Limit.ToString(CultureInfo.InvariantCulture)));
        using var reader = limited.CreateReader();

        using (var first = await reader.GetAsync(Recipe(blog.Slug, "zurek"), Ct))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var unknown = await reader.GetAsync(Recipe($"nie-ma-{Guid.NewGuid():N}", "zurek"), Ct))
        {
            unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var rejected = await reader.GetAsync(Recipe(blog.Slug, "zurek"), Ct);

        (await rejected.ErrorCodeAsync(HttpStatusCode.TooManyRequests)).ShouldBe(CommonErrors.TooManyRequests);
        int.Parse(rejected.Header("Retry-After").ShouldNotBeNull(), CultureInfo.InvariantCulture).ShouldBeGreaterThan(0);

        // Its own counter: the panel's endpoints are not affected.
        using var health = await reader.GetAsync(new Uri("/api/health", UriKind.Relative), Ct);
        health.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task BehindTheIngress_LimitIsCountedPerForwardedClientAddress()
    {
        await using var proxied = WithSettings(
            ("RateLimiting:Delivery:PermitLimit", Limit.ToString(CultureInfo.InvariantCulture)),
            ("ForwardedHeaders:Enabled", "true"));
        using var reader = proxied.CreateReader();
        var address = Recipe($"nie-ma-{Guid.NewGuid():N}", "zurek");

        for (var attempt = 0; attempt < Limit; attempt++)
        {
            using var allowed = await SendAsync(reader, address, "203.0.113.60");
            allowed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var limited = await SendAsync(reader, address, "203.0.113.60");
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        // Another reader behind the same ingress has its own limit; a fake address in front changes nothing.
        using var other = await SendAsync(reader, address, "203.0.113.70");
        other.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var spoofed = await SendAsync(reader, address, "198.51.100.1, 203.0.113.60");
        spoofed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task DeliveryHasNoCors_EvenFromThePanelOrigin()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Żurek");
        await using var withCors = WithSettings(("Cors:AllowedOrigins:0", PanelOrigin));
        using var reader = withCors.CreateReader();

        using var request = new HttpRequestMessage(HttpMethod.Get, Recipe(blog.Slug, "zurek"));
        request.Headers.Add("Origin", PanelOrigin);
        using var response = await reader.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Header("Access-Control-Allow-Origin").ShouldBeNull();
        response.Header("Access-Control-Allow-Credentials").ShouldBeNull();

        using var preflight = new HttpRequestMessage(HttpMethod.Options, Recipe(blog.Slug, "zurek"));
        preflight.Headers.Add("Origin", PanelOrigin);
        preflight.Headers.Add("Access-Control-Request-Method", "GET");
        using var preflightResponse = await reader.SendAsync(preflight, Ct);
        preflightResponse.Header("Access-Control-Allow-Origin").ShouldBeNull();
    }

    private WebApplicationFactory<Program> WithSettings(params (string Key, string Value)[] settings)
        => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config =>
                config.AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))));

    private static Task<HttpResponseMessage> SendAsync(HttpClient reader, Uri address, string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        return reader.SendAsync(request, Ct);
    }
}
