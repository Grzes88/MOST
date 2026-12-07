using System.Net;
using Most.Core.Errors;
using static Most.IntegrationTests.Features.Content.DeliveryApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>Through workspace B's address nothing of workspace A is visible, even under the same recipe slug.</summary>
[Collection(ApiCollection.Name)]
public sealed class DeliveryIsolationTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachWorkspaceSeesOnlyItsOwnRecipesAndCategories()
    {
        using var a = await factory.CreateBlogAsync();
        using var b = await factory.CreateBlogAsync();
        await a.AddRecipeAsync("Żurek");
        await a.AddRecipeAsync("Tylko w A");
        await a.Owner.CreateCategoryAsync(a.Workspace.Id, "Desery A");
        await b.AddRecipeAsync("Żurek", ingredients: [new { quantity = 1m, unit = "l", name = "Zakwas B" }]);
        using var reader = factory.CreateReader();

        // The same slug in both: each address gives its own workspace's recipe.
        using var fromA = await reader.GetAsync(Recipe(a.Slug, "zurek"), Ct);
        using var fromB = await reader.GetAsync(Recipe(b.Slug, "zurek"), Ct);
        (await fromA.JsonAsync()).GetProperty("ingredients")[0].GetProperty("name").GetString().ShouldBe("Zakwas");
        (await fromB.JsonAsync()).GetProperty("ingredients")[0].GetProperty("name").GetString().ShouldBe("Zakwas B");

        // A's recipe through B's address: the same 404 as anything else that is not there.
        using var foreign = await reader.GetAsync(Recipe(b.Slug, "tylko-w-a"), Ct);
        (await foreign.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);
        using var foreignRelated = await reader.GetAsync(Related(b.Slug, "tylko-w-a"), Ct);
        (await foreignRelated.ErrorCodeAsync()).ShouldBe(ContentErrors.DeliveryNotFound);

        // Lists, related and categories of B contain only B's data.
        using var listB = await reader.GetAsync(DeliveryApi.Recipes(b.Slug), Ct);
        (await listB.JsonAsync()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).ShouldBe(["zurek"]);
        using var relatedB = await reader.GetAsync(Related(b.Slug, "zurek"), Ct);
        (await relatedB.JsonAsync()).GetArrayLength().ShouldBe(0);
        using var categoriesB = await reader.GetAsync(Categories(b.Slug), Ct);
        (await categoriesB.JsonAsync()).GetProperty("items").EnumerateArray()
            .Select(c => (c.GetProperty("name").GetString(), c.GetProperty("recipeCount").GetInt32()))
            .ShouldBe([("Zupy", 1)]);

        // And A still sees its own two.
        using var listA = await reader.GetAsync(DeliveryApi.Recipes(a.Slug), Ct);
        (await listA.JsonAsync()).GetProperty("totalCount").GetInt32().ShouldBe(2);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
