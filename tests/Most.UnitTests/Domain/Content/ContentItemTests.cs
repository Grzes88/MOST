using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;
using static Most.UnitTests.Domain.Content.RecipeDetailsTests;

namespace Most.UnitTests.Domain.Content;

public sealed class ContentItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid WorkspaceId = Guid.CreateVersion7();
    private static readonly Guid Author = Guid.CreateVersion7();
    private static readonly Guid Editor = Guid.CreateVersion7();

    [Fact]
    public void CreateRecipe_IsEmptyDraft()
    {
        var recipe = ContentItem.CreateRecipe(WorkspaceId, Author, "  Żurek  ", "zurek", Now);

        recipe.Id.ShouldNotBe(Guid.Empty);
        recipe.WorkspaceId.ShouldBe(WorkspaceId);
        recipe.Type.ShouldBe(ContentType.Recipe);
        recipe.Title.ShouldBe("Żurek");
        recipe.Slug.ShouldBe("zurek");
        recipe.Status.ShouldBe(ContentStatus.Draft);
        recipe.PublishedAt.ShouldBeNull();
        recipe.Tags.ShouldBeEmpty();
        recipe.Recipe.ShouldNotBeNull().Ingredients.ShouldBeEmpty();
        (recipe.CreatedAt, recipe.CreatedBy, recipe.UpdatedAt, recipe.UpdatedBy).ShouldBe((Now, Author, Now, Author));
        recipe.StateAt(Now).ShouldBe(ContentPublicationState.Draft);
    }

    [Theory]
    [InlineData("", ContentErrors.TitleRequired)]
    [InlineData("ab", ContentErrors.TitleLength)]
    public void CreateRecipe_WithInvalidTitle_Throws(string title, string code)
        => Should.Throw<DomainException>(() => ContentItem.CreateRecipe(WorkspaceId, Author, title, "slug", Now)).Code.ShouldBe(code);

    [Fact]
    public void Title_LongerThan120_Throws()
        => Should.Throw<DomainException>(() => ContentItem.CreateRecipe(WorkspaceId, Author, new string('x', 121), "slug", Now))
            .Code.ShouldBe(ContentErrors.TitleLength);

    [Theory]
    [InlineData("Żurek")]
    [InlineData("zurek--2")]
    public void InvalidSlug_Throws(string slug)
        => Should.Throw<DomainException>(() => ContentItem.CreateRecipe(WorkspaceId, Author, "Żurek", slug, Now))
            .Code.ShouldBe(ContentErrors.SlugInvalid);

    [Theory]
    [InlineData("nowy")]
    [InlineData(" NOWY ")]
    [InlineData("strona")]
    [InlineData(" Strona ")]
    public void ReservedSlug_Throws_OnCreateAndChange(string slug)
    {
        Should.Throw<DomainException>(() => ContentItem.CreateRecipe(WorkspaceId, Author, "Nowy", slug, Now))
            .Code.ShouldBe(ContentErrors.SlugReserved);

        var recipe = ContentItem.CreateRecipe(WorkspaceId, Author, "Nowy", "nowy-2", Now);
        Should.Throw<DomainException>(() => recipe.ChangeSlug(slug, Editor, Now))
            .Code.ShouldBe(ContentErrors.SlugReserved);
        recipe.Slug.ShouldBe("nowy-2");
    }

    [Fact]
    public void UpdateRecipe_SetsEverythingAndTouches()
    {
        var recipe = Draft();
        var categoryId = Guid.CreateVersion7();
        var later = Now.AddMinutes(5);

        recipe.UpdateRecipe(
            "Żurek na zakwasie", " Najlepszy żurek. ", categoryId, ["wielkanoc", "zupy"], "Żurek", "Opis SEO",
            Data([Ingredient("Zakwas")], [Step("Zagotuj.")]) with { Servings = 4 }, Editor, later);

        recipe.Title.ShouldBe("Żurek na zakwasie");
        recipe.Summary.ShouldBe("Najlepszy żurek.");
        recipe.CategoryId.ShouldBe(categoryId);
        recipe.Tags.ShouldBe(["wielkanoc", "zupy"]);
        recipe.Recipe!.Servings.ShouldBe(4);
        (recipe.UpdatedAt, recipe.UpdatedBy).ShouldBe((later, Editor));
        (recipe.CreatedAt, recipe.CreatedBy).ShouldBe((Now, Author));
    }

    [Fact]
    public void UpdateRecipe_KeepsIngredientKeysAcrossSaves_AndCleansSteps()
    {
        var recipe = Draft();
        recipe.UpdateRecipe("Żurek", null, null, [], null, null, Data(Ingredient("Zakwas"), Ingredient("Kiełbasa")), Author, Now);
        var sourdough = recipe.Recipe!.Ingredients[0].Key;
        var sausage = recipe.Recipe.Ingredients[1].Key;
        recipe.UpdateRecipe(
            "Żurek", null, null, [], null, null,
            Data([Ingredient("Kiełbasa", sausage), Ingredient("Zakwas", sourdough)], [Step("Gotuj.", sourdough, sausage)]),
            Author, Now);

        recipe.Recipe.Ingredients.Select(i => i.Key).ShouldBe([sausage, sourdough]);

        recipe.UpdateRecipe(
            "Żurek", null, null, [], null, null,
            Data([Ingredient("Zakwas", sourdough)], [Step("Gotuj.", sourdough, sausage)]),
            Author, Now);

        recipe.Recipe.Steps[0].IngredientKeys.ShouldBe([sourdough]);
    }

    [Theory]
    [InlineData("Wielkanoc")]
    [InlineData("a")]
    public void InvalidTag_Throws(string tag)
        => Should.Throw<DomainException>(() => Draft().UpdateRecipe("Żurek", null, null, [tag], null, null, RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.TagInvalid);

    [Fact]
    public void Tags_LimitsAndDuplicates()
    {
        Should.Throw<DomainException>(() => Draft().UpdateRecipe("Żurek", null, null, ["zupy", " zupy"], null, null, RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.TagDuplicate);
        Should.Throw<DomainException>(() => Draft().UpdateRecipe(
                "Żurek", null, null, [.. Enumerable.Range(10, 16).Select(i => $"t{i}")], null, null, RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.TagsTooMany);
    }

    [Fact]
    public void TextLimits_SummaryAndSeo()
    {
        Should.Throw<DomainException>(() => Draft().UpdateRecipe("Żurek", new string('x', 301), null, [], null, null, RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.SummaryTooLong);
        Should.Throw<DomainException>(() => Draft().UpdateRecipe("Żurek", null, null, [], new string('x', 71), null, RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.SeoTitleTooLong);
        Should.Throw<DomainException>(() => Draft().UpdateRecipe("Żurek", null, null, [], null, new string('x', 161), RecipeDetailsData.Empty, Author, Now))
            .Code.ShouldBe(ContentErrors.SeoDescriptionTooLong);
    }

    [Fact]
    public void Publish_IncompleteDraft_ListsWhatIsMissing()
    {
        var exception = Should.Throw<DomainException>(() => Draft().Publish(null, Author, Now));

        exception.Code.ShouldBe(ContentErrors.RecipeIncomplete);
        exception.FieldErrors.Keys.ShouldBe(
            ["summary", "categoryId", "recipe.servings", "recipe.ingredients", "recipe.steps", ContentItem.CoverImageField],
            ignoreOrder: true);
        exception.FieldErrors["categoryId"].ShouldBe([ContentErrors.CategoryRequired]);
    }

    [Fact]
    public void Publish_Now_And_Scheduled()
    {
        var recipe = Complete();

        recipe.Publish(null, Editor, Now);
        recipe.Status.ShouldBe(ContentStatus.Published);
        recipe.PublishedAt.ShouldBe(Now);
        recipe.StateAt(Now).ShouldBe(ContentPublicationState.Published);

        // Publishing again without a time keeps the original publication time.
        recipe.Publish(null, Editor, Now.AddDays(1));
        recipe.PublishedAt.ShouldBe(Now);

        var scheduled = Complete();
        scheduled.Publish(Now.AddDays(2), Editor, Now);
        scheduled.StateAt(Now).ShouldBe(ContentPublicationState.Scheduled);
        scheduled.StateAt(Now.AddDays(2)).ShouldBe(ContentPublicationState.Published);
    }

    [Fact]
    public void Publish_InThePast_Throws()
        => Should.Throw<DomainException>(() => Complete().Publish(Now.AddMinutes(-1), Author, Now))
            .Code.ShouldBe(ContentErrors.PublishAtInPast);

    [Fact]
    public void Unpublish_ReturnsToDraft_ThenItCanBeDeleted()
    {
        var recipe = Complete();
        recipe.Publish(null, Author, Now);

        Should.Throw<DomainException>(recipe.EnsureCanBeDeleted).Code.ShouldBe(ContentErrors.PublishedCannotBeDeleted);

        recipe.Unpublish(Author, Now);

        recipe.Status.ShouldBe(ContentStatus.Draft);
        recipe.PublishedAt.ShouldBeNull();
        Should.NotThrow(recipe.EnsureCanBeDeleted);
    }

    [Fact]
    public void ChangeSlug_OfDraft_GivesNoRedirect()
    {
        var recipe = Draft();

        recipe.ChangeSlug("zurek-domowy", Author, Now).ShouldBeNull();
        recipe.Slug.ShouldBe("zurek-domowy");
    }

    [Fact]
    public void ChangeSlug_OfPublished_GivesRedirectFromOldSlug()
    {
        var recipe = Complete();
        recipe.Publish(null, Author, Now);

        var redirect = recipe.ChangeSlug(" Zurek-Domowy ", Author, Now).ShouldNotBeNull();

        recipe.Slug.ShouldBe("zurek-domowy");
        (redirect.WorkspaceId, redirect.Type, redirect.OldSlug, redirect.ContentItemId).ShouldBe((WorkspaceId, ContentType.Recipe, "zurek", recipe.Id));
        recipe.ChangeSlug("zurek-domowy", Author, Now).ShouldBeNull();
    }

    [Fact]
    public void Category_CreateRenameAndValidate()
    {
        var category = ContentCategory.Create(WorkspaceId, ContentType.Recipe, " Zupy ", "zupy", 3);

        (category.Name, category.Slug, category.SortOrder).ShouldBe(("Zupy", "zupy", 3));
        category.Rename("Zupy i kremy", "zupy-i-kremy");
        category.Slug.ShouldBe("zupy-i-kremy");
        Should.Throw<DomainException>(() => category.Rename("Z", "z")).Code.ShouldBe(ContentErrors.CategoryNameLength);
        Should.Throw<DomainException>(() => category.Rename("Zupy", "Zupy!")).Code.ShouldBe(ContentErrors.SlugInvalid);
        Should.Throw<DomainException>(() => ContentCategory.Create(WorkspaceId, (ContentType)9, "Zupy", "zupy", 0))
            .Code.ShouldBe(ContentErrors.TypeInvalid);
    }

    [Fact]
    public void Publish_WithoutCover_OrItsAltText_IsIncomplete()
    {
        var recipe = Complete(cover: null);
        Should.Throw<DomainException>(() => recipe.Publish(null, Author, Now))
            .FieldErrors[ContentItem.CoverImageField].ShouldBe([ContentErrors.CoverImageRequired]);

        recipe.SetCover(Image(altText: null), Author, Now);
        var missing = Should.Throw<DomainException>(() => recipe.Publish(null, Author, Now)).FieldErrors.ShouldHaveSingleItem();
        missing.Key.ShouldBe(ContentItem.CoverImageField);
        missing.Value.ShouldBe([ContentErrors.CoverImageAltTextRequired]);

        recipe.CoverImage!.ChangeAltText("Żurek w misce");
        Should.NotThrow(() => recipe.Publish(null, Author, Now));
    }

    [Fact]
    public void SetCover_SetsAndRemoves_AndTouches()
    {
        var recipe = Draft();
        var image = Image();
        var later = Now.AddMinutes(5);

        recipe.SetCover(image, Editor, later);
        (recipe.CoverImageId, recipe.CoverImage).ShouldBe((image.Id, image));
        (recipe.UpdatedAt, recipe.UpdatedBy).ShouldBe((later, Editor));

        recipe.SetCover(null, Author, Now);
        (recipe.CoverImageId, recipe.CoverImage).ShouldBe((null, null));
    }

    [Fact]
    public void SetCover_ImageOfAnotherWorkspace_Throws()
        => Should.Throw<DomainException>(() => Draft().SetCover(Image(workspaceId: Guid.CreateVersion7()), Author, Now))
            .Code.ShouldBe(ContentErrors.CoverImageInvalid);

    [Fact]
    public void Unpublish_PublishedWithoutCover_Works()
    {
        // Recipes published before covers were required (005a) can still be taken back to drafts.
        var recipe = Complete();
        recipe.Publish(null, Author, Now);
        recipe.SetCover(null, Author, Now);

        recipe.Unpublish(Author, Now);

        recipe.Status.ShouldBe(ContentStatus.Draft);
    }

    private static MediaAsset Image(string? altText = "Żurek w misce", Guid? workspaceId = null)
        => MediaAsset.Create(workspaceId ?? WorkspaceId, Author, "image/jpeg", 1200, 800, 300_000, altText, Now);

    private static ContentItem Draft() => ContentItem.CreateRecipe(WorkspaceId, Author, "Żurek", "zurek", Now);

    private static ContentItem Complete() => Complete(Image());

    private static ContentItem Complete(MediaAsset? cover)
    {
        var recipe = Draft();
        recipe.UpdateRecipe(
            "Żurek", "Na zakwasie.", Guid.CreateVersion7(), [], null, null,
            Data([Ingredient("Zakwas")], [Step("Zagotuj.")]) with { Servings = 4 }, Author, Now);
        recipe.SetCover(cover, Author, Now);
        return recipe;
    }
}
