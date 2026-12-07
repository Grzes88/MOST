using System.Net;
using System.Net.Http.Json;
using Most.Application.Common;
using Most.Application.Features.Content.Categories.Models;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>A recipe and a category of workspace A can be neither seen nor changed from workspace B.</summary>
[Collection(ApiCollection.Name)]
public sealed class ContentIsolationTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RecipeAndCategoryOfA_AreInvisibleAndUnchangeableFromB()
    {
        var ownerA = await factory.CreateUserAsync();
        var ownerB = await factory.CreateUserAsync();
        var a = await factory.CreateWorkspaceAsync(members: (ownerA, WorkspaceRole.Owner));
        var b = await factory.CreateWorkspaceAsync(members: (ownerB, WorkspaceRole.Owner));
        using var clientA = factory.CreateClientFor(ownerA);
        using var clientB = factory.CreateClientFor(ownerB);

        var (published, category) = await clientA.CreateCompleteRecipeAsync(a.Id, publish: true, "Żurek");
        var draft = await clientA.CreateRecipeAsync(a.Id, "Szkic A");
        var emptyCategory = await clientA.CreateCategoryAsync(a.Id, "Pusta A");
        var recipeOfA = await clientA.GetRecipeAsync(a.Id, published);
        await clientB.CreateRecipeAsync(b.Id, "Żurek");

        // Lists in B show only B's data.
        var recipesB = await clientB.GetFromJsonAsync<PagedResult<RecipeListItemDto>>(Recipes(b.Id), TestJson.Options, Ct);
        recipesB!.Items.Select(r => r.Id).ShouldNotContain(published);
        recipesB.Items.Select(r => r.Id).ShouldNotContain(draft);
        recipesB.Items.Single().Slug.ShouldBe("zurek");
        var categoriesB = await clientB.GetFromJsonAsync<PagedResult<ContentCategoryDto>>(Categories(b.Id), TestJson.Options, Ct);
        categoriesB!.Items.ShouldBeEmpty();

        // By id through B's routes: not found, whatever the operation.
        HttpResponseMessage[] responses =
        [
            await clientB.GetAsync(Recipe(b.Id, published), Ct),
            await clientB.PutAsJsonAsync(Recipe(b.Id, published), CompleteBody(recipeOfA, category, title: "Przejęty"), Ct),
            await clientB.PostAsJsonAsync(Recipe(b.Id, draft, "publish"), new { }, Ct),
            await clientB.PostAsync(Recipe(b.Id, published, "unpublish"), null, Ct),
            await clientB.DeleteAsync(Recipe(b.Id, draft), Ct),
            await clientB.GetAsync(Category(b.Id, category), Ct),
            await clientB.PutAsJsonAsync(Category(b.Id, category), new { name = "Przejęta" }, Ct),
            await clientB.DeleteAsync(Category(b.Id, emptyCategory), Ct)
        ];
        foreach (var response in responses)
        {
            (await response.ErrorAsync(HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
            response.Dispose();
        }

        // B's reorder cannot include A's categories.
        using var reorder = await clientB.PutAsJsonAsync(CategoryOrder(b.Id), new { type = "Recipe", ids = new[] { category } }, Ct);
        (await reorder.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.CategoryOrderInvalid);

        // A's own routes from B's owner: no access to workspace A at all.
        using var foreignRoute = await clientB.GetAsync(Recipe(a.Id, published), Ct);
        (await foreignRoute.ErrorAsync(HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);

        // Nothing in A changed.
        var after = await clientA.GetRecipeAsync(a.Id, published);
        (after.Title, after.Status, after.Version).ShouldBe((recipeOfA.Title, ContentPublicationState.Published, recipeOfA.Version));
        (await clientA.GetRecipeAsync(a.Id, draft)).Status.ShouldBe(ContentPublicationState.Draft);
        (await clientA.GetFromJsonAsync<ContentCategoryDto>(Category(a.Id, category), TestJson.Options, Ct))!.Name.ShouldStartWith("Zupy");
        (await clientA.GetAsync(Category(a.Id, emptyCategory), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
