using System.Net;
using System.Net.Http.Json;
using Most.Application.Common;
using Most.Application.Features.Content.Categories.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

[Collection(ApiCollection.Name)]
public sealed class ContentCategoriesTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_Rename_Reorder_AndList()
    {
        var (client, workspaceId) = await OwnerAsync();
        var soups = await client.CreateCategoryAsync(workspaceId, "Zupy");
        var desserts = await client.CreateCategoryAsync(workspaceId, "Desery");
        var soups2 = await client.CreateCategoryAsync(workspaceId, "Zupy!");

        var list = await ListAsync(client, workspaceId);
        list.Items.Select(c => (c.Id, c.Slug, c.SortOrder)).ShouldBe([(soups, "zupy", 0), (desserts, "desery", 1), (soups2, "zupy-2", 2)]);

        using var renamed = await client.PutAsJsonAsync(Category(workspaceId, soups2), new { name = "Zupy krem", slug = "zupy-krem" }, Ct);
        renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var keptSlug = await client.PutAsJsonAsync(Category(workspaceId, desserts), new { name = "Słodkości" }, Ct);
        keptSlug.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var slugTaken = await client.PutAsJsonAsync(Category(workspaceId, desserts), new { name = "Słodkości", slug = "zupy" }, Ct);
        (await slugTaken.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(ContentErrors.SlugTaken);

        using var reordered = await client.PutAsJsonAsync(CategoryOrder(workspaceId), new { type = "Recipe", ids = new[] { soups2, desserts, soups } }, Ct);
        reordered.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ListAsync(client, workspaceId)).Items.Select(c => (c.Name, c.Slug)).ShouldBe([("Zupy krem", "zupy-krem"), ("Słodkości", "desery"), ("Zupy", "zupy")]);
        var single = await client.GetFromJsonAsync<ContentCategoryDto>(Category(workspaceId, desserts), TestJson.Options, Ct);
        single!.Type.ShouldBe(ContentType.Recipe);
    }

    [Fact]
    public async Task Reorder_MustListEveryCategoryOnce()
    {
        var (client, workspaceId) = await OwnerAsync();
        var soups = await client.CreateCategoryAsync(workspaceId, "Zupy");
        await client.CreateCategoryAsync(workspaceId, "Desery");

        using var missing = await client.PutAsJsonAsync(CategoryOrder(workspaceId), new { type = "Recipe", ids = new[] { soups } }, Ct);
        using var repeated = await client.PutAsJsonAsync(CategoryOrder(workspaceId), new { type = "Recipe", ids = new[] { soups, soups } }, Ct);

        (await missing.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.CategoryOrderInvalid);
        (await repeated.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(CommonErrors.ValidationFailed);
    }

    [Fact]
    public async Task Delete_CategoryInUse_IsConflict_EmptyOneIsDeleted()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (_, usedCategory) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false);
        var empty = await client.CreateCategoryAsync(workspaceId, "Pusta");

        using var inUse = await client.DeleteAsync(Category(workspaceId, usedCategory), Ct);
        (await inUse.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(ContentErrors.CategoryInUse);

        using var deleted = await client.DeleteAsync(Category(workspaceId, empty), Ct);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync(client, workspaceId)).Items.Select(c => c.Id).ShouldBe([usedCategory]);
    }

    [Fact]
    public async Task Create_WithTooShortName_IsValidationError()
    {
        var (client, workspaceId) = await OwnerAsync();

        using var response = await client.PostAsJsonAsync(Categories(workspaceId), new { type = "Recipe", name = "Z" }, Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Errors!["name"].ShouldNotBeEmpty();
    }

    private async Task<(HttpClient Client, Guid WorkspaceId)> OwnerAsync()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        return (factory.CreateClientFor(owner), workspace.Id);
    }

    private static async Task<PagedResult<ContentCategoryDto>> ListAsync(HttpClient client, Guid workspaceId)
        => (await client.GetFromJsonAsync<PagedResult<ContentCategoryDto>>(Categories(workspaceId, "?type=Recipe"), TestJson.Options, Ct)).ShouldNotBeNull();
}
