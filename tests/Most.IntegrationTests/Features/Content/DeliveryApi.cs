using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>Calls of the public Delivery API and the content they need, used by the tests.</summary>
internal static class DeliveryApi
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Uri Recipes(string workspaceSlug, string? query = null)
        => new($"/api/delivery/{workspaceSlug}/recipes{query}", UriKind.Relative);

    public static Uri Recipe(string workspaceSlug, string slug, string? query = null)
        => new($"/api/delivery/{workspaceSlug}/recipes/{slug}{query}", UriKind.Relative);

    public static Uri Related(string workspaceSlug, string slug, string? query = null)
        => new($"/api/delivery/{workspaceSlug}/recipes/{slug}/related{query}", UriKind.Relative);

    public static Uri Categories(string workspaceSlug, string? query = null)
        => new($"/api/delivery/{workspaceSlug}/categories{query}", UriKind.Relative);

    /// <summary>A reader without a token or cookies that sees redirects instead of following them.</summary>
    public static HttpClient CreateReader(this WebApplicationFactory<Program> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    /// <summary>A workspace with its owner's client, a category and a cover image for its recipes.</summary>
    public static async Task<Blog> CreateBlogAsync(this MostApiFactory factory, bool demo = false)
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(demo: demo, members: (owner, WorkspaceRole.Owner));
        var client = factory.CreateClientFor(owner);
        var categoryId = await client.CreateCategoryAsync(workspace.Id, "Zupy");
        var cover = await client.UploadImageAsync(workspace.Id);
        return new Blog(workspace, client, categoryId, cover.Id);
    }

    /// <summary>
    /// A complete recipe in <paramref name="categoryId"/> (the blog's category by default): a draft, or published
    /// now (<paramref name="publish"/>) or at <paramref name="publishAt"/>. Returns its admin id.
    /// </summary>
    public static async Task<Guid> AddRecipeAsync(
        this Blog blog,
        string title,
        bool publish = true,
        DateTimeOffset? publishAt = null,
        Guid? categoryId = null,
        object[]? ingredients = null,
        object[]? steps = null)
    {
        var id = await blog.Owner.CreateRecipeAsync(blog.Workspace.Id, title);
        var current = await blog.Owner.GetRecipeAsync(blog.Workspace.Id, id);
        using var saved = await blog.Owner.PutAsJsonAsync(
            ContentApi.Recipe(blog.Workspace.Id, id),
            CompleteBody(current, categoryId ?? blog.CategoryId, ingredients: ingredients, steps: steps, coverImageId: blog.CoverId),
            Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent, await saved.Content.ReadAsStringAsync(Ct));

        if (publish || publishAt is not null)
        {
            using var published = await blog.Owner.PostAsJsonAsync(ContentApi.Recipe(blog.Workspace.Id, id, "publish"), new { publishAt }, Ct);
            published.StatusCode.ShouldBe(HttpStatusCode.NoContent, await published.Content.ReadAsStringAsync(Ct));
        }

        return id;
    }

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.ShouldBe(expected, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    /// <summary>The error code of a response with the expected status (404 by default).</summary>
    public static async Task<string> ErrorCodeAsync(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.NotFound)
        => (await response.ErrorAsync(expected)).Code;

    public static string? Header(this HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : null;

    internal sealed record Blog(Workspace Workspace, HttpClient Owner, Guid CategoryId, Guid CoverId) : IDisposable
    {
        public string Slug => Workspace.Slug;

        public void Dispose() => Owner.Dispose();
    }
}
