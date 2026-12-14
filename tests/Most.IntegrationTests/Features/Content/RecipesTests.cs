using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Common;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.DAL;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

[Collection(ApiCollection.Name)]
public sealed class RecipesTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_MakesDraftWithSlugFromTitle_AndSuffixOnCollision()
    {
        var (client, workspaceId) = await OwnerAsync();

        var first = await client.GetRecipeAsync(workspaceId, await client.CreateRecipeAsync(workspaceId, "Gołąbki w sosie"));
        var second = await client.GetRecipeAsync(workspaceId, await client.CreateRecipeAsync(workspaceId, "Gołąbki  w sosie!"));
        var third = await client.GetRecipeAsync(workspaceId, await client.CreateRecipeAsync(workspaceId, "Gołąbki w sosie"));

        (first.Slug, second.Slug, third.Slug).ShouldBe(("golabki-w-sosie", "golabki-w-sosie-2", "golabki-w-sosie-3"));
        first.Status.ShouldBe(ContentPublicationState.Draft);
        first.Recipe.Ingredients.ShouldBeEmpty();
        first.Version.ShouldNotBe(0u);
    }

    [Fact]
    public async Task Create_WithoutTitle_IsValidationError()
    {
        var (client, workspaceId) = await OwnerAsync();

        using var response = await client.PostAsJsonAsync(Recipes(workspaceId), new { title = "ab" }, Ct);

        var error = await response.ErrorAsync(HttpStatusCode.BadRequest);
        error.Code.ShouldBe(CommonErrors.ValidationFailed);
        error.Errors!["title"].ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Save_KeepsOrderAndIngredientKeys_InJsonb()
    {
        var (client, workspaceId) = await OwnerAsync();
        var categoryId = await client.CreateCategoryAsync(workspaceId);
        var id = await client.CreateRecipeAsync(workspaceId);
        var sourdough = Guid.CreateVersion7();
        var sausage = Guid.CreateVersion7();
        // Names deliberately not in alphabetical order; the order must survive the round trip.
        string[] names = ["Zakwas", "Woda", "Kiełbasa biała", "Boczek", "Ziemniaki", "Czosnek", "Majeranek", "Jajka", "Sól", "Pieprz", "Chrzan", "Śmietana"];
        object[] ingredients =
        [
            .. names.Select((name, i) => (object)new
            {
                key = i == 0 ? sourdough : i == 2 ? sausage : (Guid?)null,
                quantity = i % 3 == 0 ? (decimal?)(i + 0.25m) : null,
                unit = i % 3 == 0 ? "g" : null,
                name,
                note = i == 1 ? "zimna" : null,
                group = i < 6 ? "Zupa" : "Do podania"
            })
        ];
        object[] steps =
        [
            new { text = "Ugotuj kiełbasę.", timerSeconds = 1200, timerLabel = "gotowanie kiełbasy", ingredientKeys = new[] { sausage } },
            new { text = "Wlej zakwas.", ingredientKeys = new[] { sourdough, sausage } },
            new { text = "Dopraw do smaku." }
        ];

        var current = await client.GetRecipeAsync(workspaceId, id);
        using var saved = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId, ingredients: ingredients, steps: steps), Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var recipe = await client.GetRecipeAsync(workspaceId, id);
        recipe.Recipe.Ingredients.Select(i => i.Name).ShouldBe(names);
        recipe.Recipe.Ingredients[0].Key.ShouldBe(sourdough);
        recipe.Recipe.Ingredients[2].Key.ShouldBe(sausage);
        recipe.Recipe.Ingredients.Select(i => i.Key).ShouldAllBe(k => k != Guid.Empty);
        recipe.Recipe.Ingredients.Select(i => i.Key).Distinct().Count().ShouldBe(names.Length);
        recipe.Recipe.Ingredients[3].Quantity.ShouldBe(3.25m);
        recipe.Recipe.Ingredients[1].Note.ShouldBe("zimna");
        recipe.Recipe.Ingredients[6].Group.ShouldBe("Do podania");
        recipe.Recipe.Steps.Select(s => s.Text).ShouldBe(["Ugotuj kiełbasę.", "Wlej zakwas.", "Dopraw do smaku."]);
        recipe.Recipe.Steps[0].TimerSeconds.ShouldBe(1200);
        recipe.Recipe.Steps[0].TimerLabel.ShouldBe("gotowanie kiełbasy");
        recipe.Recipe.Steps[1].IngredientKeys.ShouldBe([sourdough, sausage]);
        recipe.Recipe.Difficulty.ShouldBe(Difficulty.Easy);
        recipe.Tags.ShouldBe(["wielkanoc", "zupy"]);

        // The stored document itself: arrays in jsonb keep their order.
        using var document = JsonDocument.Parse(await StoredRecipeJsonAsync(workspaceId, id));
        var stored = Property(document.RootElement, "Ingredients").EnumerateArray().Select(i => Property(i, "Name").GetString()).ToList();
        stored.ShouldBe(names);
        Property(document.RootElement, "Steps").EnumerateArray().Select(s => Property(s, "Text").GetString())
            .ShouldBe(["Ugotuj kiełbasę.", "Wlej zakwas.", "Dopraw do smaku."]);

        // Reordering keeps the keys; removing an ingredient removes its key from the steps.
        var reordered = recipe.Recipe.Ingredients.Reverse().Where(i => i.Key != sausage)
            .Select(i => (object)new { key = i.Key, i.Quantity, i.Unit, i.Name, i.Note, i.Group }).ToArray();
        using var resaved = await client.PutAsJsonAsync(
            Recipe(workspaceId, id),
            CompleteBody(recipe, categoryId, ingredients: reordered, steps: steps),
            Ct);
        resaved.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await client.GetRecipeAsync(workspaceId, id);
        after.Recipe.Ingredients.Select(i => i.Key).ShouldBe(recipe.Recipe.Ingredients.Reverse().Where(i => i.Key != sausage).Select(i => i.Key));
        after.Recipe.Steps.Select(s => s.IngredientKeys).ShouldBe([[], [sourdough], []]);
    }

    [Fact]
    public async Task Save_WithUnknownIngredientKeyInStep_IsRejected()
    {
        var (client, workspaceId) = await OwnerAsync();
        var categoryId = await client.CreateCategoryAsync(workspaceId);
        var id = await client.CreateRecipeAsync(workspaceId);
        var current = await client.GetRecipeAsync(workspaceId, id);

        using var response = await client.PutAsJsonAsync(
            Recipe(workspaceId, id),
            CompleteBody(current, categoryId, steps: [new { text = "Wymieszaj.", ingredientKeys = new[] { Guid.CreateVersion7() } }]),
            Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.StepIngredientUnknown);
    }

    [Fact]
    public async Task Save_WithStaleVersion_IsConflict()
    {
        var (client, workspaceId) = await OwnerAsync();
        var categoryId = await client.CreateCategoryAsync(workspaceId);
        var id = await client.CreateRecipeAsync(workspaceId);
        var read = await client.GetRecipeAsync(workspaceId, id);

        using var first = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(read, categoryId, title: "Pierwsza zmiana"), Ct);
        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var second = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(read, categoryId, title: "Druga zmiana"), Ct);

        var error = await second.ErrorAsync(HttpStatusCode.Conflict);
        error.Code.ShouldBe(ContentErrors.ConcurrencyConflict);
        (await client.GetRecipeAsync(workspaceId, id)).Title.ShouldBe("Pierwsza zmiana");
    }

    [Fact]
    public async Task Publish_IncompleteRecipe_ListsMissingFields()
    {
        var (client, workspaceId) = await OwnerAsync();
        var id = await client.CreateRecipeAsync(workspaceId);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.PostAsJsonAsync(Recipe(workspaceId, id, "publish"), new { }, Ct);

        var error = await response.ErrorAsync(HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ContentErrors.RecipeIncomplete);
        error.Errors!.Keys.ShouldBe(["summary", "categoryId", "recipe.servings", "recipe.ingredients", "recipe.steps", "recipe.coverImage"], ignoreOrder: true);
        error.Errors["categoryId"].ShouldBe(["Wybierz kategorię."]);
    }

    [Fact]
    public async Task Publish_Schedule_Unpublish_AndComputedStatusInList()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (published, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true, "Opublikowany");
        var (scheduled, _) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false, "Zaplanowany");
        var draft = await client.CreateRecipeAsync(workspaceId, "Szkic");
        var publishAt = DateTimeOffset.UtcNow.AddDays(2);

        using var schedule = await client.PostAsJsonAsync(Recipe(workspaceId, scheduled, "publish"), new { publishAt }, Ct);
        schedule.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var withoutBody = await client.PostAsync(Recipe(workspaceId, published, "publish"), null, Ct);
        withoutBody.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var all = await ListAsync(client, workspaceId);
        // Most recently changed first: publishing again touched the published recipe last.
        all.Items.Select(r => r.Id).ShouldBe([published, scheduled, draft]);
        all.Items.Select(r => r.Status).ShouldBe([ContentPublicationState.Published, ContentPublicationState.Scheduled, ContentPublicationState.Draft]);
        all.Items[1].PublishedAt!.Value.ShouldBe(publishAt, TimeSpan.FromMilliseconds(1));
        all.Items[0].CategoryName.ShouldNotBeNull();
        all.Items[2].CategoryName.ShouldBeNull();

        (await ListAsync(client, workspaceId, "?status=Scheduled")).Items.Select(r => r.Id).ShouldBe([scheduled]);
        (await ListAsync(client, workspaceId, "?status=Published")).Items.Select(r => r.Id).ShouldBe([published]);
        (await ListAsync(client, workspaceId, "?status=Draft")).Items.Select(r => r.Id).ShouldBe([draft]);
        (await ListAsync(client, workspaceId, $"?categoryId={categoryId}")).Items.Select(r => r.Id).ShouldBe([published]);
        (await ListAsync(client, workspaceId, "?tag=wielkanoc")).Items.Select(r => r.Id).ShouldBe([published, scheduled]);
        (await ListAsync(client, workspaceId, "?search=PLANOW")).Items.Select(r => r.Id).ShouldBe([scheduled]);
        (await ListAsync(client, workspaceId, "?sort=title")).Items.Select(r => r.Title).ShouldBe(["Opublikowany", "Szkic", "Zaplanowany"]);
        (await ListAsync(client, workspaceId, "?pageSize=2")).TotalCount.ShouldBe(3);

        using var unpublished = await client.PostAsync(Recipe(workspaceId, scheduled, "unpublish"), null, Ct);
        unpublished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var back = await client.GetRecipeAsync(workspaceId, scheduled);
        back.Status.ShouldBe(ContentPublicationState.Draft);
        back.PublishedAt.ShouldBeNull();
    }

    [Fact]
    public async Task List_WithUnknownSort_IsValidationError()
    {
        var (client, workspaceId) = await OwnerAsync();

        using var response = await client.GetAsync(Recipes(workspaceId, "?sort=random"), Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Errors!["sort"].ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Publish_InThePast_IsRejected()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, _) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false);

        using var response = await client.PostAsJsonAsync(Recipe(workspaceId, id, "publish"), new { publishAt = DateTimeOffset.UtcNow.AddHours(-1) }, Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.PublishAtInPast);
    }

    [Fact]
    public async Task SlugChange_OfPublishedRecipe_KeepsRedirect_AndBlocksOldSlugForOthers()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true, "Żurek");
        var current = await client.GetRecipeAsync(workspaceId, id);
        current.Slug.ShouldBe("zurek");

        using var changed = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId, slug: "zurek-staropolski"), Ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetRecipeAsync(workspaceId, id)).Slug.ShouldBe("zurek-staropolski");
        (await RedirectsAsync(workspaceId, id)).ShouldBe(["zurek"]);

        // Another recipe cannot take the old slug, explicitly or from its title.
        var otherId = await client.CreateRecipeAsync(workspaceId, "Żurek");
        var other = await client.GetRecipeAsync(workspaceId, otherId);
        other.Slug.ShouldBe("zurek-2");
        using var taken = await client.PutAsJsonAsync(Recipe(workspaceId, otherId), CompleteBody(other, categoryId, slug: "zurek"), Ct);
        (await taken.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(ContentErrors.SlugTaken);
        using var takenCurrent = await client.PutAsJsonAsync(Recipe(workspaceId, otherId), CompleteBody(other, categoryId, slug: "zurek-staropolski"), Ct);
        (await takenCurrent.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(ContentErrors.SlugTaken);

        // Going back to the old slug makes it current again instead of a redirect to itself.
        var renamed = await client.GetRecipeAsync(workspaceId, id);
        using var back = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(renamed, categoryId, slug: "zurek"), Ct);
        back.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RedirectsAsync(workspaceId, id)).ShouldBe(["zurek-staropolski"]);
    }

    [Fact]
    public async Task SlugChange_OfDraft_LeavesNoRedirect()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false, "Bigos");
        var current = await client.GetRecipeAsync(workspaceId, id);

        using var changed = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId, slug: "bigos-mysliwski"), Ct);

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RedirectsAsync(workspaceId, id)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Nowy", "nowy")]
    [InlineData("Strona", "strona")]
    public async Task ReservedSlug_IsSkippedFromTitle_AndRefusedOnSave(string title, string reserved)
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false, title);
        var current = await client.GetRecipeAsync(workspaceId, id);
        current.Slug.ShouldBe($"{reserved}-2");

        using var refused = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId, slug: reserved), Ct);

        (await refused.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.SlugReserved);
    }

    [Fact]
    public async Task GetBySlug_FindsCurrentAndOldSlug_ButNotADraftsOldSlug()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true, "Pierogi ruskie");
        var current = await client.GetRecipeAsync(workspaceId, id);
        using (var changed = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, categoryId, slug: "pierogi-z-serem"), Ct))
        {
            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await GetBySlugAsync(client, workspaceId, "pierogi-z-serem")).Id.ShouldBe(id);
        var byOld = await GetBySlugAsync(client, workspaceId, "PIEROGI-RUSKIE");
        (byOld.Id, byOld.Slug).ShouldBe((id, "pierogi-z-serem"));

        var (draftId, draftCategory) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false, "Kopytka");
        var draft = await client.GetRecipeAsync(workspaceId, draftId);
        using (var renamed = await client.PutAsJsonAsync(Recipe(workspaceId, draftId), CompleteBody(draft, draftCategory, slug: "kopytka-domowe"), Ct))
        {
            renamed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var gone = await client.GetAsync(BySlug(workspaceId, "kopytka"), Ct);
        (await gone.ErrorAsync(HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
    }

    [Fact]
    public async Task GetBySlug_DoesNotSeeOtherWorkspaces()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (otherClient, otherWorkspaceId) = await OwnerAsync();
        var otherId = await otherClient.CreateRecipeAsync(otherWorkspaceId, "Sernik wiedeński");
        var other = await otherClient.GetRecipeAsync(otherWorkspaceId, otherId);

        using var response = await client.GetAsync(BySlug(workspaceId, other.Slug), Ct);

        (await response.ErrorAsync(HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
        using var foreign = await client.GetAsync(BySlug(otherWorkspaceId, other.Slug), Ct);
        foreign.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        otherClient.Dispose();
    }

    [Fact]
    public async Task Delete_OnlyDraft()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (id, _) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true);

        using var refused = await client.DeleteAsync(Recipe(workspaceId, id), Ct);
        (await refused.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.PublishedCannotBeDeleted);

        (await client.PostAsync(Recipe(workspaceId, id, "unpublish"), null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var deleted = await client.DeleteAsync(Recipe(workspaceId, id), Ct);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var gone = await client.GetAsync(Recipe(workspaceId, id), Ct);
        (await gone.ErrorAsync(HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
    }

    [Fact]
    public async Task Save_WithCategoryOfAnotherWorkspace_IsRejected()
    {
        var (client, workspaceId) = await OwnerAsync();
        var (otherClient, otherWorkspaceId) = await OwnerAsync();
        var foreignCategory = await otherClient.CreateCategoryAsync(otherWorkspaceId);
        var id = await client.CreateRecipeAsync(workspaceId);
        var current = await client.GetRecipeAsync(workspaceId, id);

        using var response = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(current, foreignCategory), Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.CategoryInvalid);
        otherClient.Dispose();
    }

    private async Task<(HttpClient Client, Guid WorkspaceId)> OwnerAsync()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        return (factory.CreateClientFor(owner), workspace.Id);
    }

    private static Uri BySlug(Guid workspaceId, string slug)
        => new($"/api/workspaces/{workspaceId}/recipes/by-slug/{slug}", UriKind.Relative);

    private static async Task<RecipeDto> GetBySlugAsync(HttpClient client, Guid workspaceId, string slug)
        => (await client.GetFromJsonAsync<RecipeDto>(BySlug(workspaceId, slug), TestJson.Options, Ct)).ShouldNotBeNull();

    private static async Task<PagedResult<RecipeListItemDto>> ListAsync(HttpClient client, Guid workspaceId, string? query = null)
        => (await client.GetFromJsonAsync<PagedResult<RecipeListItemDto>>(Recipes(workspaceId, query), TestJson.Options, Ct)).ShouldNotBeNull();

    private async Task<List<string>> RedirectsAsync(Guid workspaceId, Guid contentItemId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        return await db.Database
            .SqlQuery<string>($"SELECT old_slug AS \"Value\" FROM content.content_slug_redirects WHERE workspace_id = {workspaceId} AND content_item_id = {contentItemId} ORDER BY old_slug")
            .ToListAsync(Ct);
    }

    private async Task<string> StoredRecipeJsonAsync(Guid workspaceId, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        return await db.Database
            .SqlQuery<string>($"SELECT recipe::text AS \"Value\" FROM content.content_items WHERE workspace_id = {workspaceId} AND id = {id}")
            .SingleAsync(Ct);
    }

    // The stored property names follow EF's JSON mapping; matched without regard to case.
    private static JsonElement Property(JsonElement element, string name)
        => element.EnumerateObject().Single(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
}
