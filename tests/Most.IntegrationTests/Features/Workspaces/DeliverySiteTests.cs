using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Most.Core.Entities.Workspaces;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Features.Content;
using Most.IntegrationTests.Features.Operator;
using static Most.IntegrationTests.Features.Content.ContentApi;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Workspaces;

/// <summary>Delivery <c>site</c> and <c>redirects</c> (spec 006b, docs/api/delivery.md).</summary>
[Collection(ApiCollection.Name)]
public sealed class DeliverySiteTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WorkspaceWithoutSettings_GetsDefaults()
    {
        using var blog = await factory.CreateBlogAsync();
        using var reader = factory.CreateReader();

        using var response = await reader.GetAsync(Site(blog.Slug), Ct);

        var site = await response.JsonAsync();
        site.GetProperty("name").GetString().ShouldBe(blog.Workspace.Name);
        site.GetProperty("accentColor").GetString().ShouldBe(WorkspaceSite.DefaultAccentColor);
        site.GetProperty("language").GetString().ShouldBe("pl");
        foreach (var empty in new[] { "tagline", "contactEmail", "about", "privacyPolicy", "domain", "nextPublishAt" })
        {
            site.GetProperty(empty).ValueKind.ShouldBe(JsonValueKind.Null, empty);
        }

        var social = site.GetProperty("socialLinks");
        foreach (var platform in new[] { "youTube", "instagram", "facebook", "tikTok", "pinterest" })
        {
            social.GetProperty(platform).ValueKind.ShouldBe(JsonValueKind.Null, platform);
        }

        response.Header("Cache-Control").ShouldBe("public, max-age=60");
        response.Header("ETag").ShouldNotBeNull();
    }

    [Fact]
    public async Task SavedSettings_DomainAndNearestScheduledPublication_AreDelivered()
    {
        using var blog = await factory.CreateBlogAsync();
        using (var saved = await blog.Owner.PutAsJsonAsync(SiteSettingsTests.SiteUri(blog.Workspace.Id), SiteSettingsTests.ValidBody(), Ct))
        {
            saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var domain = SiteDomainTests.UniqueDomain();
        using var op = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));
        using (var set = await op.PutAsJsonAsync(SiteDomainTests.DomainUri(blog.Workspace.Id), new { domain }, Ct))
        {
            set.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var now = factory.Clock.GetUtcNow();
        await blog.AddRecipeAsync("Żurek");
        await blog.AddRecipeAsync("Bigos", publishAt: now.AddDays(3));
        await blog.AddRecipeAsync("Sernik", publishAt: now.AddDays(1));
        await blog.AddRecipeAsync("Szkic", publish: false);
        using var reader = factory.CreateReader();

        var site = await (await reader.GetAsync(Site(blog.Slug), Ct)).JsonAsync();

        site.GetProperty("name").GetString().ShouldBe("Rondelek");
        site.GetProperty("tagline").GetString().ShouldBe("Przepisy na co dzień");
        site.GetProperty("contactEmail").GetString().ShouldBe("kontakt@rondelek.test");
        site.GetProperty("socialLinks").GetProperty("instagram").GetString().ShouldBe("https://instagram.com/rondelek");
        site.GetProperty("about").GetString().ShouldBe("# O mnie\n\nGotuję **codziennie**.");
        site.GetProperty("domain").GetString().ShouldBe(domain);
        site.GetProperty("nextPublishAt").GetDateTimeOffset().ShouldBe(now.AddDays(1), TimeSpan.FromSeconds(1));
        site.TryGetProperty("id", out _).ShouldBeFalse();
        site.TryGetProperty("workspaceId", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task UnknownOrDemoWorkspace_GetsTheSame404()
    {
        using var demo = await factory.CreateBlogAsync(demo: true);
        using var reader = factory.CreateReader();

        using var unknown = await reader.GetAsync(Site($"nie-ma-{Guid.NewGuid():N}"), Ct);
        using var demoSite = await reader.GetAsync(Site(demo.Slug), Ct);
        using var unknownRedirects = await reader.GetAsync(Redirects($"nie-ma-{Guid.NewGuid():N}"), Ct);

        (await unknown.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
        (await demoSite.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
        (await unknownRedirects.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
    }

    [Fact]
    public async Task Redirects_ListOldSlugsOfVisibleRecipesOnly()
    {
        using var blog = await factory.CreateBlogAsync();
        var published = await blog.AddRecipeAsync("Żurek");
        await RenameAsync(blog, published, "zurek-staropolski");
        var unpublished = await blog.AddRecipeAsync("Bigos");
        await RenameAsync(blog, unpublished, "bigos-mysliwski");
        using (var back = await blog.Owner.PostAsJsonAsync(ContentApi.Recipe(blog.Workspace.Id, unpublished, "unpublish"), new { }, Ct))
        {
            back.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var reader = factory.CreateReader();

        var page = await (await reader.GetAsync(Redirects(blog.Slug, "?type=Recipe"), Ct)).JsonAsync();

        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.ShouldHaveSingleItem();
        items[0].GetProperty("from").GetString().ShouldBe("zurek");
        items[0].GetProperty("to").GetString().ShouldBe("zurek-staropolski");
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(100);
    }

    [Theory]
    [InlineData("?pageSize=101", "pageSize")]
    [InlineData("?page=0", "page")]
    [InlineData("?type=Video", "type")] // refused by model binding, which names the property "Type"
    public async Task Redirects_WithInvalidPaging_AreBadRequest(string query, string field)
    {
        using var blog = await factory.CreateBlogAsync();
        using var reader = factory.CreateReader();

        using var response = await reader.GetAsync(Redirects(blog.Slug, query), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Errors!.Keys
            .ShouldContain(key => string.Equals(key, field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SiteOfAnotherWorkspace_IsNeverMixedIn()
    {
        using var blogA = await factory.CreateBlogAsync();
        using var blogB = await factory.CreateBlogAsync();
        using (var saved = await blogB.Owner.PutAsJsonAsync(
                   SiteSettingsTests.SiteUri(blogB.Workspace.Id),
                   SiteSettingsTests.ValidBody() with { DisplayName = "Tylko B" },
                   Ct))
        {
            saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var reader = factory.CreateReader();

        var siteA = await (await reader.GetAsync(Site(blogA.Slug), Ct)).JsonAsync();
        var siteB = await (await reader.GetAsync(Site(blogB.Slug), Ct)).JsonAsync();

        siteA.GetProperty("name").GetString().ShouldBe(blogA.Workspace.Name);
        siteB.GetProperty("name").GetString().ShouldBe("Tylko B");
    }

    private static Uri Site(string workspaceSlug) => new($"/api/delivery/{workspaceSlug}/site", UriKind.Relative);

    private static Uri Redirects(string workspaceSlug, string? query = null)
        => new($"/api/delivery/{workspaceSlug}/redirects{query}", UriKind.Relative);

    private static async Task RenameAsync(Blog blog, Guid recipeId, string slug)
    {
        var current = await blog.Owner.GetRecipeAsync(blog.Workspace.Id, recipeId);
        using var response = await blog.Owner.PutAsJsonAsync(
            ContentApi.Recipe(blog.Workspace.Id, recipeId),
            CompleteBody(current, blog.CategoryId, slug: slug, coverImageId: blog.CoverId),
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }
}
