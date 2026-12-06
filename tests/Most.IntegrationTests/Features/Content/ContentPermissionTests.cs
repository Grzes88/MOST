using System.Net;
using System.Net.Http.Json;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>
/// The permission table of spec 005 for the default roles: Owner — everything; Editor — creates and edits drafts,
/// does not publish, delete or change published recipes; Viewer — reads only; anonymous — 401. Media: uploading
/// needs Create, the alternative text Edit, deleting Delete.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ContentPermissionTests(MostApiFactory factory)
{
    private const HttpStatusCode Ok = HttpStatusCode.OK;
    private const HttpStatusCode Created = HttpStatusCode.Created;
    private const HttpStatusCode NoContent = HttpStatusCode.NoContent;
    private const HttpStatusCode Forbidden = HttpStatusCode.Forbidden;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string, HttpStatusCode, HttpStatusCode, HttpStatusCode> Operations() => new()
    {
        // operation, Owner, Editor, Viewer
        { "GetRecipes", Ok, Ok, Ok },
        { "GetRecipe", Ok, Ok, Ok },
        { "CreateRecipe", Created, Created, Forbidden },
        { "UpdateDraft", NoContent, NoContent, Forbidden },
        { "UpdatePublished", NoContent, Forbidden, Forbidden },
        { "Publish", NoContent, Forbidden, Forbidden },
        { "Schedule", NoContent, Forbidden, Forbidden },
        { "Unpublish", NoContent, Forbidden, Forbidden },
        { "DeleteDraft", NoContent, Forbidden, Forbidden },
        { "GetCategories", Ok, Ok, Ok },
        { "GetCategory", Ok, Ok, Ok },
        { "CreateCategory", Created, Created, Forbidden },
        { "UpdateCategory", NoContent, NoContent, Forbidden },
        { "ReorderCategories", NoContent, NoContent, Forbidden },
        { "DeleteCategory", NoContent, Forbidden, Forbidden },
        { "GetMedia", Ok, Ok, Ok },
        { "UploadMedia", Created, Created, Forbidden },
        { "UpdateMedia", Ok, Ok, Forbidden },
        { "DeleteMedia", NoContent, Forbidden, Forbidden }
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Roles_GetWhatThePermissionTableSays(string operation, HttpStatusCode owner, HttpStatusCode editor, HttpStatusCode viewer)
    {
        foreach (var (role, expected) in new[] { (WorkspaceRole.Owner, owner), (WorkspaceRole.Editor, editor), (WorkspaceRole.Viewer, viewer) })
        {
            var setup = await SetupAsync();
            using var client = factory.CreateClientFor(setup.Members[role]);

            using var response = await SendAsync(client, operation, setup);

            response.StatusCode.ShouldBe(expected, $"{operation} as {role}: {await response.Content.ReadAsStringAsync(Ct)}");
            if (expected == Forbidden)
            {
                var error = await response.ErrorAsync(Forbidden);
                error.Code.ShouldBe(
                    operation == "UpdatePublished" && role == WorkspaceRole.Editor
                        ? ContentErrors.PublishedEditRequiresPublish
                        : WorkspacesErrors.PermissionDenied);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Anonymous_GetsUnauthorized(string operation, HttpStatusCode owner, HttpStatusCode editor, HttpStatusCode viewer)
    {
        _ = (owner, editor, viewer);
        var setup = await SetupAsync();
        using var client = factory.CreateClient();

        using var response = await SendAsync(client, operation, setup);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, operation);
    }

    [Fact]
    public async Task Editor_CanEditAgain_AfterOwnerUnpublishes()
    {
        var setup = await SetupAsync();
        using var ownerClient = factory.CreateClientFor(setup.Members[WorkspaceRole.Owner]);
        using var editorClient = factory.CreateClientFor(setup.Members[WorkspaceRole.Editor]);

        (await ownerClient.PostAsync(Recipe(setup.WorkspaceId, setup.PublishedId, "unpublish"), null, Ct)).StatusCode.ShouldBe(NoContent);

        var current = await editorClient.GetRecipeAsync(setup.WorkspaceId, setup.PublishedId);
        using var response = await editorClient.PutAsJsonAsync(
            Recipe(setup.WorkspaceId, setup.PublishedId),
            CompleteBody(current, setup.CategoryId, title: "Żurek poprawiony"),
            Ct);
        response.StatusCode.ShouldBe(NoContent);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, string operation, Setup s)
    {
        var w = s.WorkspaceId;
        return operation switch
        {
            "GetRecipes" => await client.GetAsync(Recipes(w), Ct),
            "GetRecipe" => await client.GetAsync(Recipe(w, s.DraftId), Ct),
            "CreateRecipe" => await client.PostAsJsonAsync(Recipes(w), new { title = "Nowy przepis" }, Ct),
            "UpdateDraft" => await client.PutAsJsonAsync(Recipe(w, s.DraftId), CompleteBody(s.Draft, s.CategoryId, title: "Zmieniony"), Ct),
            "UpdatePublished" => await client.PutAsJsonAsync(Recipe(w, s.PublishedId), CompleteBody(s.Published, s.CategoryId, title: "Zmieniony"), Ct),
            "Publish" => await client.PostAsJsonAsync(Recipe(w, s.CompleteDraftId, "publish"), new { }, Ct),
            "Schedule" => await client.PostAsJsonAsync(Recipe(w, s.CompleteDraftId, "publish"), new { publishAt = DateTimeOffset.UtcNow.AddDays(3) }, Ct),
            "Unpublish" => await client.PostAsync(Recipe(w, s.PublishedId, "unpublish"), null, Ct),
            "DeleteDraft" => await client.DeleteAsync(Recipe(w, s.DraftId), Ct),
            "GetCategories" => await client.GetAsync(Categories(w, "?type=Recipe"), Ct),
            "GetCategory" => await client.GetAsync(Category(w, s.CategoryId), Ct),
            "CreateCategory" => await client.PostAsJsonAsync(Categories(w), new { type = "Recipe", name = "Desery" }, Ct),
            "UpdateCategory" => await client.PutAsJsonAsync(Category(w, s.CategoryId), new { name = "Zupy i kremy" }, Ct),
            "ReorderCategories" => await client.PutAsJsonAsync(CategoryOrder(w), new { type = "Recipe", ids = s.CategoryIds.Reverse().ToArray() }, Ct),
            "DeleteCategory" => await client.DeleteAsync(Category(w, s.EmptyCategoryId), Ct),
            "GetMedia" => await client.GetAsync(Media(w, s.UnusedMediaId), Ct),
            "UploadMedia" => await client.PostAsync(Media(w), UploadBody(TestImages.Png(), altText: "Nowe zdjęcie"), Ct),
            "UpdateMedia" => await client.PutAsJsonAsync(Media(w, s.UnusedMediaId), new { altText = "Zmieniony opis" }, Ct),
            "DeleteMedia" => await client.DeleteAsync(Media(w, s.UnusedMediaId), Ct),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null)
        };
    }

    private async Task<Setup> SetupAsync()
    {
        var members = new Dictionary<WorkspaceRole, Core.Entities.Identity.User>
        {
            [WorkspaceRole.Owner] = await factory.CreateUserAsync(),
            [WorkspaceRole.Editor] = await factory.CreateUserAsync(),
            [WorkspaceRole.Viewer] = await factory.CreateUserAsync()
        };
        var workspace = await factory.CreateWorkspaceAsync(members: [.. members.Select(m => (m.Value, m.Key))]);
        using var owner = factory.CreateClientFor(members[WorkspaceRole.Owner]);

        var (publishedId, categoryId) = await owner.CreateCompleteRecipeAsync(workspace.Id, publish: true, "Opublikowany");
        var (completeDraftId, _) = await owner.CreateCompleteRecipeAsync(workspace.Id, publish: false, "Gotowy szkic");
        var draftId = await owner.CreateRecipeAsync(workspace.Id, "Szkic");
        var emptyCategoryId = await owner.CreateCategoryAsync(workspace.Id, "Pusta");
        var unusedMedia = await owner.UploadImageAsync(workspace.Id);

        // Reorder lists every category of the type.
        using var all = await owner.GetAsync(Categories(workspace.Id), Ct);
        var categoryIds = (await all.Content.ReadFromJsonAsync<Application.Common.PagedResult<Application.Features.Content.Categories.Models.ContentCategoryDto>>(TestJson.Options, Ct))!
            .Items.Select(c => c.Id).ToList();

        return new Setup(
            workspace.Id,
            members,
            draftId,
            await owner.GetRecipeAsync(workspace.Id, draftId),
            publishedId,
            await owner.GetRecipeAsync(workspace.Id, publishedId),
            completeDraftId,
            categoryId,
            emptyCategoryId,
            categoryIds,
            unusedMedia.Id);
    }

    private sealed record Setup(
        Guid WorkspaceId,
        Dictionary<WorkspaceRole, Core.Entities.Identity.User> Members,
        Guid DraftId,
        Application.Features.Content.Recipes.Models.RecipeDto Draft,
        Guid PublishedId,
        Application.Features.Content.Recipes.Models.RecipeDto Published,
        Guid CompleteDraftId,
        Guid CategoryId,
        Guid EmptyCategoryId,
        IReadOnlyList<Guid> CategoryIds,
        Guid UnusedMediaId);
}
