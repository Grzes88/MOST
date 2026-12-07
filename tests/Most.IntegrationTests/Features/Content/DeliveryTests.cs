using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Most.Core.Errors;
using Most.Infrastructure.Hosting;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>The public Delivery API: visibility, the response model, redirects and HTTP caching (spec 005d).</summary>
[Collection(ApiCollection.Name)]
public sealed class DeliveryTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PublishedRecipe_HasThePublicModel_WithoutInternalFields()
    {
        using var blog = await factory.CreateBlogAsync();
        Guid sourKey = Guid.CreateVersion7(), sausageKey = Guid.CreateVersion7();
        await blog.AddRecipeAsync(
            "Żurek na zakwasie",
            ingredients:
            [
                new { key = sourKey, quantity = 500m, unit = "ml", name = "Zakwas", group = "Zupa" },
                new { key = sausageKey, quantity = 0.5m, unit = "kg", name = "Biała kiełbasa", note = "parzona", group = "Zupa" },
                new { name = "Sól", note = "do smaku" }
            ],
            steps:
            [
                new { text = "Ugotuj kiełbasę.", timerSeconds = 1200, timerLabel = "gotowanie kiełbasy", ingredientKeys = new[] { sausageKey } },
                new { text = "Wlej zakwas.", ingredientKeys = new[] { sourKey } }
            ]);
        using var reader = factory.CreateReader();

        using var response = await reader.GetAsync(Recipe(blog.Slug, "zurek-na-zakwasie"), Ct);
        var recipe = await response.JsonAsync();

        recipe.GetProperty("slug").GetString().ShouldBe("zurek-na-zakwasie");
        recipe.GetProperty("title").GetString().ShouldBe("Żurek na zakwasie");
        recipe.GetProperty("language").GetString().ShouldBe("pl");
        recipe.GetProperty("servings").GetInt32().ShouldBe(4);
        recipe.GetProperty("difficulty").GetString().ShouldBe("Easy");
        recipe.GetProperty("category").GetProperty("slug").GetString().ShouldBe("zupy");
        recipe.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["wielkanoc", "zupy"]);
        recipe.GetProperty("publishedAt").GetDateTimeOffset().ShouldBeLessThanOrEqualTo(DateTimeOffset.UtcNow);
        recipe.GetProperty("seo").GetProperty("title").GetString().ShouldBe("Żurek");

        var times = recipe.GetProperty("times");
        (times.GetProperty("prepMinutes").GetInt32(), times.GetProperty("totalMinutes").GetInt32()).ShouldBe((20, 60));
        (times.GetProperty("prepTime").GetString(), times.GetProperty("cookTime").GetString(), times.GetProperty("totalTime").GetString())
            .ShouldBe(("PT20M", "PT40M", "PT1H"));

        var image = recipe.GetProperty("image");
        image.GetProperty("alt").GetString().ShouldBe("Żurek w glinianej misce");
        var variants = image.GetProperty("variants").EnumerateArray().ToList();
        variants.ShouldNotBeEmpty();
        variants[0].GetProperty("url").GetString()!.ShouldEndWith(".webp");
        variants[0].GetProperty("width").GetInt32().ShouldBeGreaterThan(0);

        var ingredients = recipe.GetProperty("ingredients").EnumerateArray().ToList();
        ingredients.Select(i => i.GetProperty("text").GetString()).ShouldBe(["500 ml Zakwas", "0,5 kg Biała kiełbasa (parzona)", "Sól (do smaku)"]);
        ingredients[1].GetProperty("key").GetGuid().ShouldBe(sausageKey);
        ingredients[1].GetProperty("quantity").GetDecimal().ShouldBe(0.5m);
        (ingredients[1].GetProperty("unit").GetString(), ingredients[1].GetProperty("name").GetString(), ingredients[1].GetProperty("note").GetString())
            .ShouldBe(("kg", "Biała kiełbasa", "parzona"));
        ingredients[1].GetProperty("group").GetString().ShouldBe("Zupa");
        ingredients[2].GetProperty("quantity").ValueKind.ShouldBe(JsonValueKind.Null);

        var step = recipe.GetProperty("steps")[0];
        step.GetProperty("timerSeconds").GetInt32().ShouldBe(1200);
        step.GetProperty("timerLabel").GetString().ShouldBe("gotowanie kiełbasy");
        step.GetProperty("ingredientKeys").EnumerateArray().Select(k => k.GetGuid()).ShouldBe([sausageKey]);

        // Nothing internal: no ids of the item, users or versions, no status.
        string[] internalFields = ["id", "version", "createdBy", "updatedBy", "createdAt", "status", "workspaceId", "categoryId", "coverImageId"];
        recipe.EnumerateObject().Select(p => p.Name).Intersect(internalFields).ShouldBeEmpty();
        image.EnumerateObject().Select(p => p.Name).ShouldNotContain("id");
        var raw = await response.Content.ReadAsStringAsync(Ct);
        raw.ShouldNotContain("\"version\"");
        raw.ShouldNotContain("\"createdBy\"");

        // Public and cacheable, never a cookie.
        response.Header("Cache-Control").ShouldBe(DeliveryCacheAttribute.CacheControl);
        response.Headers.ETag.ShouldNotBeNull();
        response.Header("Set-Cookie").ShouldBeNull();
    }

    [Fact]
    public async Task DraftAndScheduledBeforeTime_AreNotFound_ScheduledAfterTime_IsVisible()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Szkic zupy", publish: false);
        await blog.AddRecipeAsync("Zupa na jutro", publish: false, publishAt: DateTimeOffset.UtcNow.AddDays(2));
        using var reader = factory.CreateReader();

        foreach (var slug in new[] { "szkic-zupy", "zupa-na-jutro" })
        {
            using var hidden = await reader.GetAsync(Recipe(blog.Slug, slug), Ct);
            (await hidden.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
        }

        (await ListSlugsAsync(reader, blog.Slug)).ShouldBeEmpty();

        using (factory.Clock.Advance(TimeSpan.FromDays(3)))
        {
            using var visible = await reader.GetAsync(Recipe(blog.Slug, "zupa-na-jutro"), Ct);
            (await visible.JsonAsync()).GetProperty("title").GetString().ShouldBe("Zupa na jutro");
            (await ListSlugsAsync(reader, blog.Slug)).ShouldBe(["zupa-na-jutro"]);

            using var draft = await reader.GetAsync(Recipe(blog.Slug, "szkic-zupy"), Ct);
            draft.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task UnknownSuspendedAndDemoWorkspaces_AnswerExactlyLikeADraft()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Zupa", publish: false);
        using var suspended = await factory.CreateBlogAsync();
        await suspended.AddRecipeAsync("Zupa");
        using var demo = await factory.CreateBlogAsync(demo: true);
        await demo.AddRecipeAsync("Zupa");
        using var reader = factory.CreateReader();

        // The suspended blog worked until it was suspended; the cached workspace expires with the suspension.
        (await reader.GetAsync(Recipe(suspended.Slug, "zupa"), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await factory.SetSuspendedAsync(suspended.Workspace.Id, suspended: true);
        await factory.InvalidateWorkspaceAsync(suspended.Workspace.Id);

        Uri[] addresses =
        [
            Recipe(blog.Slug, "zupa"),
            Recipe(blog.Slug, "nie-ma-takiej"),
            Recipe($"nie-ma-{Guid.NewGuid():N}", "zupa"),
            Recipe("Zly_Adres!", "zupa"),
            Recipe(suspended.Slug, "zupa"),
            Recipe(demo.Slug, "zupa")
        ];

        var answers = new List<string>();
        foreach (var address in addresses)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue("pl"));
            using var response = await reader.SendAsync(request, Ct);

            var body = await response.JsonAsync(HttpStatusCode.NotFound);
            answers.Add(string.Join(
                " | ",
                body.GetProperty("code").GetString(),
                body.GetProperty("reason").GetString(),
                body.GetProperty("statusCode").GetInt32(),
                response.Header("Cache-Control"),
                response.Header("Content-Language"),
                response.Header("Content-Type"),
                response.Header("ETag") ?? "-"));
        }

        answers.Distinct().ShouldBe([$"{ContentErrors.DeliveryNotFound} | Nie znaleziono strony. | 404 | no-store | pl | application/json; charset=utf-8 | -"]);

        // Lists and categories of an unavailable workspace are the same 404, not an empty list.
        foreach (var address in new[] { DeliveryApi.Recipes(demo.Slug), Categories(suspended.Slug), Related(demo.Slug, "zupa") })
        {
            using var response = await reader.GetAsync(address, Ct);
            (await response.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
        }
    }

    [Fact]
    public async Task SignedInCaller_IsStillAnAnonymousReader()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Szkic", publish: false);

        // The owner may edit the draft, but Delivery never shows drafts, whoever asks.
        using var response = await blog.Owner.GetAsync(Recipe(blog.Slug, "szkic"), Ct);

        (await response.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
    }

    [Fact]
    public async Task OldSlug_Redirects301ToTheCurrentAddress()
    {
        using var blog = await factory.CreateBlogAsync();
        var id = await blog.AddRecipeAsync("Żurek");
        var current = await blog.Owner.GetRecipeAsync(blog.Workspace.Id, id);
        using (var renamed = await blog.Owner.PutAsJsonAsync(
                   ContentApi.Recipe(blog.Workspace.Id, id),
                   ContentApi.CompleteBody(current, blog.CategoryId, slug: "zurek-staropolski"),
                   Ct))
        {
            renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var reader = factory.CreateReader();

        using var moved = await reader.GetAsync(Recipe(blog.Slug, "zurek"), Ct);

        var body = await moved.JsonAsync(HttpStatusCode.MovedPermanently);
        moved.Headers.Location.ShouldBe(new Uri($"/api/delivery/{blog.Slug}/recipes/zurek-staropolski", UriKind.Relative));
        body.GetProperty("redirectTo").GetString().ShouldBe("zurek-staropolski");
        moved.Header("Cache-Control").ShouldBe(DeliveryCacheAttribute.CacheControl);

        using var target = await reader.GetAsync(moved.Headers.Location, Ct);
        (await target.JsonAsync()).GetProperty("slug").GetString().ShouldBe("zurek-staropolski");

        // Only the recipe route redirects; related needs the current slug.
        using var related = await reader.GetAsync(Related(blog.Slug, "zurek"), Ct);
        (await related.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
    }

    [Fact]
    public async Task ETag_MatchingRequest_Gets304WithTheSameHeaders_AndAChangeGetsANewOne()
    {
        using var blog = await factory.CreateBlogAsync();
        var id = await blog.AddRecipeAsync("Rosół");
        using var reader = factory.CreateReader();

        using var first = await reader.GetAsync(Recipe(blog.Slug, "rosol"), Ct);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var etag = first.Headers.ETag.ShouldNotBeNull();
        etag.IsWeak.ShouldBeFalse();

        using var notModified = await SendWithETagAsync(reader, Recipe(blog.Slug, "rosol"), etag);
        notModified.StatusCode.ShouldBe(HttpStatusCode.NotModified);
        notModified.Headers.ETag.ShouldBe(etag);
        notModified.Header("Cache-Control").ShouldBe(first.Header("Cache-Control"));
        (await notModified.Content.ReadAsByteArrayAsync(Ct)).ShouldBeEmpty();

        // Same for lists.
        using var list = await reader.GetAsync(DeliveryApi.Recipes(blog.Slug), Ct);
        using var listNotModified = await SendWithETagAsync(reader, DeliveryApi.Recipes(blog.Slug), list.Headers.ETag!);
        listNotModified.StatusCode.ShouldBe(HttpStatusCode.NotModified);

        var current = await blog.Owner.GetRecipeAsync(blog.Workspace.Id, id);
        using (var changed = await blog.Owner.PutAsJsonAsync(
                   ContentApi.Recipe(blog.Workspace.Id, id),
                   ContentApi.CompleteBody(current, blog.CategoryId, title: "Rosół z kury"),
                   Ct))
        {
            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var fresh = await SendWithETagAsync(reader, Recipe(blog.Slug, "rosol"), etag);
        (await fresh.JsonAsync()).GetProperty("title").GetString().ShouldBe("Rosół z kury");
        fresh.Headers.ETag.ShouldNotBe(etag);
    }

    [Fact]
    public async Task List_ShowsVisibleRecipesNewestFirst_ByCategoryAndTag()
    {
        using var blog = await factory.CreateBlogAsync();
        var desserts = await blog.Owner.CreateCategoryAsync(blog.Workspace.Id, "Desery");
        await blog.AddRecipeAsync("Barszcz");
        await blog.AddRecipeAsync("Sernik", categoryId: desserts);
        await blog.AddRecipeAsync("Szkic", publish: false);
        await blog.AddRecipeAsync("Jutro", publish: false, publishAt: DateTimeOffset.UtcNow.AddDays(1));
        using var reader = factory.CreateReader();

        (await ListSlugsAsync(reader, blog.Slug)).ShouldBe(["sernik", "barszcz"]);
        (await ListSlugsAsync(reader, blog.Slug, "?category=desery")).ShouldBe(["sernik"]);
        (await ListSlugsAsync(reader, blog.Slug, "?category=nieznana")).ShouldBeEmpty();
        (await ListSlugsAsync(reader, blog.Slug, "?tag=wielkanoc")).ShouldBe(["sernik", "barszcz"]);
        (await ListSlugsAsync(reader, blog.Slug, "?tag=lato")).ShouldBeEmpty();

        using var page = await reader.GetAsync(DeliveryApi.Recipes(blog.Slug, "?page=2&pageSize=1"), Ct);
        var paged = await page.JsonAsync();
        paged.GetProperty("totalCount").GetInt32().ShouldBe(2);
        paged.GetProperty("items")[0].GetProperty("slug").GetString().ShouldBe("barszcz");
        paged.GetProperty("items")[0].GetProperty("category").GetProperty("name").GetString().ShouldBe("Zupy");
        paged.GetProperty("items")[0].GetProperty("image").GetProperty("variants").GetArrayLength().ShouldBeGreaterThan(0);

        using var tooBig = await reader.GetAsync(DeliveryApi.Recipes(blog.Slug, "?pageSize=101"), Ct);
        (await tooBig.ErrorCodeAsync(HttpStatusCode.BadRequest)).ShouldBe(CommonErrors.ValidationFailed);
    }

    [Fact]
    public async Task Categories_CountOnlyVisibleRecipes()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.Owner.CreateCategoryAsync(blog.Workspace.Id, "Desery");
        await blog.AddRecipeAsync("Barszcz");
        await blog.AddRecipeAsync("Szkic", publish: false);
        await blog.AddRecipeAsync("Jutro", publish: false, publishAt: DateTimeOffset.UtcNow.AddDays(1));
        using var reader = factory.CreateReader();

        using var response = await reader.GetAsync(Categories(blog.Slug, "?type=Recipe"), Ct);

        var items = (await response.JsonAsync()).GetProperty("items").EnumerateArray()
            .Select(c => (c.GetProperty("name").GetString(), c.GetProperty("slug").GetString(), c.GetProperty("recipeCount").GetInt32()))
            .ToList();
        items.ShouldBe([("Zupy", "zupy", 1), ("Desery", "desery", 0)]);
    }

    [Fact]
    public async Task Related_AreOtherVisibleRecipesOfTheSameCategory()
    {
        using var blog = await factory.CreateBlogAsync();
        var desserts = await blog.Owner.CreateCategoryAsync(blog.Workspace.Id, "Desery");
        await blog.AddRecipeAsync("Żurek");
        await blog.AddRecipeAsync("Barszcz");
        await blog.AddRecipeAsync("Rosół");
        await blog.AddRecipeAsync("Kapuśniak");
        await blog.AddRecipeAsync("Szkic", publish: false);
        await blog.AddRecipeAsync("Jutro", publish: false, publishAt: DateTimeOffset.UtcNow.AddDays(1));
        await blog.AddRecipeAsync("Sernik", categoryId: desserts);
        using var reader = factory.CreateReader();

        (await RelatedSlugsAsync(reader, blog.Slug, "zurek")).ShouldBe(["kapusniak", "rosol", "barszcz"]);
        (await RelatedSlugsAsync(reader, blog.Slug, "zurek", "?limit=12")).ShouldBe(["kapusniak", "rosol", "barszcz"]);
        (await RelatedSlugsAsync(reader, blog.Slug, "kapusniak", "?limit=1")).ShouldBe(["rosol"]);
        (await RelatedSlugsAsync(reader, blog.Slug, "sernik")).ShouldBeEmpty();

        using var hidden = await reader.GetAsync(Related(blog.Slug, "szkic"), Ct);
        (await hidden.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);

        using var tooMany = await reader.GetAsync(Related(blog.Slug, "zurek", "?limit=13"), Ct);
        var error = await tooMany.JsonAsync(HttpStatusCode.BadRequest);
        error.GetProperty("errors").GetProperty("limit").GetArrayLength().ShouldBe(1);
    }

    private static async Task<List<string?>> ListSlugsAsync(HttpClient reader, string workspaceSlug, string? query = null)
    {
        using var response = await reader.GetAsync(DeliveryApi.Recipes(workspaceSlug, query), Ct);
        return [.. (await response.JsonAsync()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString())];
    }

    private static async Task<List<string?>> RelatedSlugsAsync(HttpClient reader, string workspaceSlug, string slug, string? query = null)
    {
        using var response = await reader.GetAsync(Related(workspaceSlug, slug, query), Ct);
        return [.. (await response.JsonAsync()).EnumerateArray().Select(i => i.GetProperty("slug").GetString())];
    }

    private static Task<HttpResponseMessage> SendWithETagAsync(HttpClient reader, Uri address, EntityTagHeaderValue etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.IfNoneMatch.Add(etag);
        return reader.SendAsync(request, Ct);
    }
}
