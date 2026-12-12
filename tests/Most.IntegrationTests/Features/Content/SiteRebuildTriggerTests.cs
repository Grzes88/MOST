using System.Net;
using System.Net.Http.Json;
using static Most.IntegrationTests.Features.Content.ContentApi;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>
/// Which changes ask for a blog rebuild (spec 006b, issue #39): everything readers can see does; drafts and
/// deleting (only drafts can be deleted) do not. Site settings and the domain: <c>SiteSettingsTests</c>,
/// <c>SiteDomainTests</c>. The real trigger (Hangfire, GitHub): <c>SiteRebuildHangfireTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SiteRebuildTriggerTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Publishing_Scheduling_AndUnpublishing_RequestARebuild()
    {
        using var blog = await factory.CreateBlogAsync();
        var draft = await blog.AddRecipeAsync("Żurek", publish: false);
        var baseline = Count(blog);

        await PostAsync(blog, draft, "publish", new { });
        Count(blog).ShouldBe(baseline + 1);

        await PostAsync(blog, draft, "unpublish", new { });
        Count(blog).ShouldBe(baseline + 2);

        await PostAsync(blog, draft, "publish", new { publishAt = factory.Clock.GetUtcNow().AddDays(2) });
        Count(blog).ShouldBe(baseline + 3);

        await PostAsync(blog, draft, "unpublish", new { });
        Count(blog).ShouldBe(baseline + 4);
    }

    [Fact]
    public async Task EditingAPublishedRecipe_RequestsARebuild_AlsoWhenOnlyItsCoverChanges()
    {
        using var blog = await factory.CreateBlogAsync();
        var recipe = await blog.AddRecipeAsync("Żurek");
        var newCover = await blog.Owner.UploadImageAsync(blog.Workspace.Id, "Żurek z jajkiem");
        var baseline = Count(blog);

        await SaveAsync(blog, recipe, title: "Żurek staropolski");
        Count(blog).ShouldBe(baseline + 1);

        await SaveAsync(blog, recipe, coverImageId: newCover.Id);
        Count(blog).ShouldBe(baseline + 2);
    }

    [Fact]
    public async Task EditingAScheduledRecipe_RequestsARebuild()
    {
        using var blog = await factory.CreateBlogAsync();
        var recipe = await blog.AddRecipeAsync("Bigos", publishAt: factory.Clock.GetUtcNow().AddDays(1));
        var baseline = Count(blog);

        await SaveAsync(blog, recipe, title: "Bigos myśliwski");

        Count(blog).ShouldBe(baseline + 1);
    }

    [Fact]
    public async Task AltTextOfACoverOfAPublishedRecipe_RequestsARebuild_OtherImagesDoNot()
    {
        using var blog = await factory.CreateBlogAsync();
        await blog.AddRecipeAsync("Żurek");
        var draftCover = await blog.Owner.UploadImageAsync(blog.Workspace.Id);
        var draft = await blog.AddRecipeAsync("Szkic", publish: false);
        await SaveAsync(blog, draft, coverImageId: draftCover.Id);
        var unused = await blog.Owner.UploadImageAsync(blog.Workspace.Id);
        var baseline = Count(blog);

        await ChangeAltAsync(blog, blog.CoverId, "Żurek w misce");
        Count(blog).ShouldBe(baseline + 1);

        await ChangeAltAsync(blog, draftCover.Id, "Szkic w misce");
        await ChangeAltAsync(blog, unused.Id, "Nieużywane");
        Count(blog).ShouldBe(baseline + 1);
    }

    [Fact]
    public async Task EveryCategoryCommand_RequestsARebuild()
    {
        using var blog = await factory.CreateBlogAsync();
        var baseline = Count(blog);

        var desserts = await blog.Owner.CreateCategoryAsync(blog.Workspace.Id, "Desery");
        Count(blog).ShouldBe(baseline + 1);

        using (var renamed = await blog.Owner.PutAsJsonAsync(Category(blog.Workspace.Id, desserts), new { name = "Słodkości" }, Ct))
        {
            renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        Count(blog).ShouldBe(baseline + 2);

        using (var reordered = await blog.Owner.PutAsJsonAsync(
                   CategoryOrder(blog.Workspace.Id),
                   new { type = "Recipe", ids = new[] { desserts, blog.CategoryId } },
                   Ct))
        {
            reordered.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        Count(blog).ShouldBe(baseline + 3);

        using (var deleted = await blog.Owner.DeleteAsync(Category(blog.Workspace.Id, desserts), Ct))
        {
            deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        Count(blog).ShouldBe(baseline + 4);
    }

    [Fact]
    public async Task Drafts_CreatingEditingAndDeletingThem_DoNotRequestARebuild()
    {
        using var blog = await factory.CreateBlogAsync();
        var baseline = Count(blog);

        var draft = await blog.Owner.CreateRecipeAsync(blog.Workspace.Id, "Szkic");
        await SaveAsync(blog, draft, title: "Szkic poprawiony");
        await blog.Owner.UploadImageAsync(blog.Workspace.Id);
        using (var deleted = await blog.Owner.DeleteAsync(ContentApi.Recipe(blog.Workspace.Id, draft), Ct))
        {
            deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        Count(blog).ShouldBe(baseline);
    }

    [Fact]
    public async Task RejectedChange_DoesNotRequestARebuild()
    {
        using var blog = await factory.CreateBlogAsync();
        var draft = await blog.Owner.CreateRecipeAsync(blog.Workspace.Id, "Niekompletny");
        var baseline = Count(blog);

        // Incomplete: publication is refused, nothing changes on the blog.
        using var refused = await blog.Owner.PostAsJsonAsync(ContentApi.Recipe(blog.Workspace.Id, draft, "publish"), new { }, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Count(blog).ShouldBe(baseline);
    }

    private int Count(Blog blog) => factory.Rebuilds.CountFor(blog.Workspace.Id);

    private static async Task PostAsync(Blog blog, Guid recipeId, string action, object body)
    {
        using var response = await blog.Owner.PostAsJsonAsync(ContentApi.Recipe(blog.Workspace.Id, recipeId, action), body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    private static async Task SaveAsync(Blog blog, Guid recipeId, string? title = null, Guid? coverImageId = null)
    {
        var current = await blog.Owner.GetRecipeAsync(blog.Workspace.Id, recipeId);
        using var response = await blog.Owner.PutAsJsonAsync(
            ContentApi.Recipe(blog.Workspace.Id, recipeId),
            CompleteBody(current, blog.CategoryId, title: title, coverImageId: coverImageId),
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
    }

    private static async Task ChangeAltAsync(Blog blog, Guid imageId, string altText)
    {
        using var response = await blog.Owner.PutAsJsonAsync(Media(blog.Workspace.Id, imageId), new { altText }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }
}
