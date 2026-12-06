using System.Net;
using System.Net.Http.Json;
using Most.Application.Features.Content.Recipes.Models;
using Most.Infrastructure.Exceptions;

namespace Most.IntegrationTests.Features.Content;

/// <summary>Calls of the content Admin API used by the tests.</summary>
internal static class ContentApi
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Uri Recipes(Guid workspaceId, string? query = null)
        => new($"/api/workspaces/{workspaceId}/recipes{query}", UriKind.Relative);

    public static Uri Recipe(Guid workspaceId, Guid id, string? action = null)
        => new($"/api/workspaces/{workspaceId}/recipes/{id}{(action is null ? null : "/" + action)}", UriKind.Relative);

    public static Uri Categories(Guid workspaceId, string? query = null)
        => new($"/api/workspaces/{workspaceId}/content-categories{query}", UriKind.Relative);

    public static Uri Category(Guid workspaceId, Guid id)
        => new($"/api/workspaces/{workspaceId}/content-categories/{id}", UriKind.Relative);

    public static Uri CategoryOrder(Guid workspaceId)
        => new($"/api/workspaces/{workspaceId}/content-categories/order", UriKind.Relative);

    public static async Task<Guid> CreateRecipeAsync(this HttpClient client, Guid workspaceId, string title = "Żurek na zakwasie")
    {
        using var response = await client.PostAsJsonAsync(Recipes(workspaceId), new { title }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.Content.ReadFromJsonAsync<Guid>(Ct);
    }

    public static async Task<Guid> CreateCategoryAsync(this HttpClient client, Guid workspaceId, string name = "Zupy")
    {
        using var response = await client.PostAsJsonAsync(Categories(workspaceId), new { type = "Recipe", name }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.Content.ReadFromJsonAsync<Guid>(Ct);
    }

    public static async Task<RecipeDto> GetRecipeAsync(this HttpClient client, Guid workspaceId, Guid id)
        => (await client.GetFromJsonAsync<RecipeDto>(Recipe(workspaceId, id), TestJson.Options, Ct)).ShouldNotBeNull();

    /// <summary>A complete recipe body (ready to publish) for <c>PUT</c>, with optional changes.</summary>
    public static object CompleteBody(
        RecipeDto current,
        Guid categoryId,
        string? slug = null,
        string? title = null,
        object[]? ingredients = null,
        object[]? steps = null,
        uint? version = null)
        => new
        {
            version = version ?? current.Version,
            title = title ?? current.Title,
            slug = slug ?? current.Slug,
            summary = "Kwaśna zupa na zakwasie żytnim.",
            categoryId,
            tags = new[] { "wielkanoc", "zupy" },
            seoTitle = "Żurek",
            seoDescription = "Przepis na żurek.",
            recipe = new
            {
                servings = 4,
                prepMinutes = 20,
                cookMinutes = 40,
                difficulty = "Easy",
                tip = "Najlepszy na drugi dzień.",
                ingredients = ingredients ?? [new { quantity = 500m, unit = "ml", name = "Zakwas" }],
                steps = steps ?? [new { text = "Zagotuj wodę." }]
            }
        };

    /// <summary>Creates a category and a complete recipe in it; publishes it when asked.</summary>
    public static async Task<(Guid RecipeId, Guid CategoryId)> CreateCompleteRecipeAsync(
        this HttpClient client,
        Guid workspaceId,
        bool publish,
        string title = "Żurek na zakwasie")
    {
        var categoryId = await client.CreateCategoryAsync(workspaceId, $"Zupy {Guid.NewGuid():N}"[..20]);
        var id = await client.CreateRecipeAsync(workspaceId, title);
        var current = await client.GetRecipeAsync(workspaceId, id);

        using var saved = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId), Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        if (publish)
        {
            using var published = await client.PostAsJsonAsync(Recipe(workspaceId, id, "publish"), new { }, Ct);
            published.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        return (id, categoryId);
    }

    public static async Task<ErrorResponse> ErrorAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
