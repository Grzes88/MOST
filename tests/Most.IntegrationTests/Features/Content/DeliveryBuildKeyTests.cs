using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>
/// The build key of the static blogs (spec 006b): its own, higher limit; a wrong key is indistinguishable from no
/// key; the key never reaches the logs.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class DeliveryBuildKeyTests(MostApiFactory factory)
{
    private const int IpLimit = 2;
    private const int BuildLimit = 5;
    private const string HeaderName = "X-Most-Build-Key";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ValidKey_GetsItsOwnHigherLimit()
    {
        var key = NewKey();
        await using var api = WithBuildKey(key);
        using var reader = api.CreateReader();
        var address = Categories($"nie-ma-{Guid.NewGuid():N}");

        for (var attempt = 0; attempt < BuildLimit; attempt++)
        {
            using var allowed = await SendAsync(reader, address, key, "203.0.113.10");
            allowed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var overBuildLimit = await SendAsync(reader, address, key, "203.0.113.10");
        overBuildLimit.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        // The build partition is separate: readers at that address still have their own limit.
        using var reader1 = await SendAsync(reader, address, key: null, "203.0.113.10");
        reader1.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task WrongKey_IsAnsweredExactlyLikeNoKey()
    {
        var key = NewKey();
        await using var api = WithBuildKey(key);
        using var reader = api.CreateReader();
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Żurek");
        var address = Recipe(blog.Slug, "zurek");

        for (var attempt = 0; attempt <= IpLimit; attempt++)
        {
            using var withoutKey = await SendAsync(reader, address, key: null, "203.0.113.20");
            using var withWrongKey = await SendAsync(reader, address, key[..^1] + "x", "203.0.113.21");

            withWrongKey.StatusCode.ShouldBe(withoutKey.StatusCode);
            withWrongKey.StatusCode.ShouldBe(attempt < IpLimit ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests);
            (await BodyAsync(withWrongKey)).ShouldBe(await BodyAsync(withoutKey));
            Headers(withWrongKey).ShouldBe(Headers(withoutKey));
        }
    }

    [Fact]
    public async Task Key_NeverAppearsInTheLogs_EvenAtTheMostDetailedLevel()
    {
        var key = NewKey();
        await using var api = WithBuildKey(key, ("Serilog:MinimumLevel:Default", "Verbose"), ("Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Verbose"));
        using var reader = api.CreateReader();
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Żurek");

        using (var valid = await SendAsync(reader, Recipe(blog.Slug, "zurek"), key, "203.0.113.30"))
        {
            valid.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var wrong = await SendAsync(reader, Recipe(blog.Slug, "nie-ma"), key[..^1] + "x", "203.0.113.30"))
        {
            wrong.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        factory.Logs.Events.ShouldNotBeEmpty();
        // Neither key nor any recognizable part of it (the random parts of the valid and the wrong key).
        var secretPart = key["build-key-".Length..^1];
        factory.Logs.Events.ShouldAllBe(e => !e.Contains(secretPart, StringComparison.Ordinal));
    }

    private static string NewKey() => $"build-key-{Guid.NewGuid():N}-{Guid.NewGuid():N}";

    private WebApplicationFactory<Program> WithBuildKey(string key, params (string Key, string Value)[] more)
        => factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Delivery:BuildKey"] = key,
                    ["ForwardedHeaders:Enabled"] = "true",
                    ["RateLimiting:Delivery:PermitLimit"] = IpLimit.ToString(CultureInfo.InvariantCulture),
                    ["RateLimiting:DeliveryBuild:PermitLimit"] = BuildLimit.ToString(CultureInfo.InvariantCulture)
                }.Concat(more.Select(m => new KeyValuePair<string, string?>(m.Key, m.Value))))));

    private static Task<HttpResponseMessage> SendAsync(HttpClient reader, Uri address, string? key, string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        if (key is not null)
        {
            request.Headers.Add(HeaderName, key);
        }

        return reader.SendAsync(request, Ct);
    }

    private static List<string> Headers(HttpResponseMessage response)
        => response.Headers.Concat(response.Content.Headers)
            .Where(h => h.Key is not "Date")
            // Both readers hit the limit in the same window; the seconds left may differ by one.
            .Select(h => h.Key == "Retry-After" ? h.Key : $"{h.Key}: {string.Join(",", h.Value)}")
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>The body without its traceId, which differs on every error.</summary>
    private static async Task<string> BodyAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        return System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", "\"traceId\":\"\"");
    }
}
