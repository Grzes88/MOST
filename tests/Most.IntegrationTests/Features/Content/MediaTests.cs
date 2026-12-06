using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Common;
using Most.Application.Features.Content.Media.Models;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.DAL;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;
using static Most.IntegrationTests.Features.Content.ContentApi;

namespace Most.IntegrationTests.Features.Content;

/// <summary>
/// Uploading, describing and deleting images against Azurite, and the cover image of recipes (spec 005b).
/// Image processing itself is covered by <c>SkiaImageProcessorTests</c> (unit tests).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class MediaTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Upload_StoresWebPVariants_ReadableByAnyone_ButNotListable()
    {
        var (workspaceId, client) = await OwnerAsync();

        var asset = await client.UploadImageAsync(workspaceId, altText: "  Żurek w misce  ", file: TestImages.Png(600, 400));

        asset.ContentType.ShouldBe("image/png");
        (asset.Width, asset.Height, asset.AltText).ShouldBe((600, 400, "Żurek w misce"));
        asset.SizeBytes.ShouldBeGreaterThan(0);
        asset.Variants.Select(v => (v.Width, v.Height)).ShouldBe([(400, 267), (600, 400)]);

        var container = MediaContainer();
        foreach (var variant in asset.Variants)
        {
            variant.Url.ShouldBe($"{container.Uri}/{workspaceId:D}/{asset.Id:D}/{variant.Width}.webp");

            var properties = (await container.GetBlobClient($"{workspaceId:D}/{asset.Id:D}/{variant.Width}.webp").GetPropertiesAsync(cancellationToken: Ct)).Value;
            properties.ContentType.ShouldBe("image/webp");
            properties.CacheControl.ShouldBe("public, max-age=31536000, immutable");

            // Anonymous read of the file at its public URL, as a browser does.
            using var anonymous = new HttpClient();
            using var file = await anonymous.GetAsync(new Uri(variant.Url), Ct);
            file.StatusCode.ShouldBe(HttpStatusCode.OK);
            file.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
            var bytes = await file.Content.ReadAsByteArrayAsync(Ct);
            Encoding.ASCII.GetString(bytes, 8, 4).ShouldBe("WEBP");
        }

        // Only the variants are stored, never the original.
        var stored = new List<string>();
        await foreach (var blob in container.GetBlobsAsync(BlobTraits.None, BlobStates.None, $"{workspaceId:D}/{asset.Id:D}/", cancellationToken: Ct))
        {
            stored.Add(blob.Name[(blob.Name.LastIndexOf('/') + 1)..]);
        }

        stored.ShouldBe(["400.webp", "600.webp"], ignoreOrder: true);

        // Public read of single files does not include listing the container.
        using (var anonymous = new HttpClient())
        {
            using var list = await anonymous.GetAsync(new Uri($"{container.Uri}?restype=container&comp=list"), Ct);
            list.IsSuccessStatusCode.ShouldBeFalse();
        }

        (await client.GetFromJsonAsync<MediaAssetDto>(Media(workspaceId, asset.Id), TestJson.Options, Ct))
            .ShouldNotBeNull().Variants.ShouldBe(asset.Variants);
    }

    [Fact]
    public async Task Upload_TextFileNamedJpg_IsRefused()
    {
        var (workspaceId, client) = await OwnerAsync();
        var text = Encoding.UTF8.GetBytes("To nie jest zdjęcie.");

        using var response = await client.PostAsync(Media(workspaceId), UploadBody(text, "zurek.jpg"), Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.MediaTypeUnsupported);
        await AssertNoFilesAsync(workspaceId);
    }

    [Fact]
    public async Task Upload_WithoutFile_OrOver10Megabytes_IsRefused()
    {
        var (workspaceId, client) = await OwnerAsync();

        using var noFile = new MultipartFormDataContent { { new StringContent("Opis"), "altText" } };
        using var missing = await client.PostAsync(Media(workspaceId), noFile, Ct);
        var missingError = await missing.ErrorAsync(HttpStatusCode.BadRequest);
        missingError.Code.ShouldBe(CommonErrors.ValidationFailed);
        missingError.Errors.ShouldNotBeNull().ShouldContainKey("file");

        var large = new byte[MediaAsset.MaxFileBytes + 1];
        TestImages.Png().CopyTo(large, 0);
        using var tooLarge = await client.PostAsync(Media(workspaceId), UploadBody(large), Ct);
        var tooLargeError = await tooLarge.ErrorAsync(HttpStatusCode.BadRequest);
        tooLargeError.Code.ShouldBe(CommonErrors.ValidationFailed);
        tooLargeError.Errors.ShouldNotBeNull()["file"].ShouldHaveSingleItem().ShouldContain("10 MB");

        await AssertNoFilesAsync(workspaceId);
    }

    [Fact]
    public async Task AltText_CanBeChangedAndRemoved_UpTo200Characters()
    {
        var (workspaceId, client) = await OwnerAsync();
        var asset = await client.UploadImageAsync(workspaceId, altText: null);
        asset.AltText.ShouldBeNull();

        using var changed = await client.PutAsJsonAsync(Media(workspaceId, asset.Id), new { altText = "Żurek z jajkiem", id = Guid.NewGuid() }, Ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await changed.Content.ReadFromJsonAsync<MediaAssetDto>(TestJson.Options, Ct))!.AltText.ShouldBe("Żurek z jajkiem");

        using var tooLong = await client.PutAsJsonAsync(Media(workspaceId, asset.Id), new { altText = new string('x', 201) }, Ct);
        (await tooLong.ErrorAsync(HttpStatusCode.BadRequest)).Errors.ShouldNotBeNull().ShouldContainKey("altText");

        using var removed = await client.PutAsJsonAsync(Media(workspaceId, asset.Id), new { altText = "" }, Ct);
        (await removed.Content.ReadFromJsonAsync<MediaAssetDto>(TestJson.Options, Ct))!.AltText.ShouldBeNull();
    }

    [Fact]
    public async Task Delete_Unused_RemovesTheFiles_Used_IsConflict()
    {
        var (workspaceId, client) = await OwnerAsync();
        var (recipeId, _) = await client.CreateCompleteRecipeAsync(workspaceId, publish: false);
        var cover = (await client.GetRecipeAsync(workspaceId, recipeId)).CoverImage.ShouldNotBeNull();
        var unused = await client.UploadImageAsync(workspaceId);

        using var inUse = await client.DeleteAsync(Media(workspaceId, cover.Id), Ct);
        (await inUse.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(ContentErrors.MediaInUse);
        (await FilesAsync(workspaceId, cover.Id)).ShouldNotBeEmpty();

        using var deleted = await client.DeleteAsync(Media(workspaceId, unused.Id), Ct);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FilesAsync(workspaceId, unused.Id)).ShouldBeEmpty();
        using var gone = await client.GetAsync(Media(workspaceId, unused.Id), Ct);
        gone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ImageOfA_CannotBeReadChangedDeletedOrUsedAsCoverFromB()
    {
        var ownerA = await factory.CreateUserAsync();
        var ownerB = await factory.CreateUserAsync();
        var a = await factory.CreateWorkspaceAsync(members: (ownerA, WorkspaceRole.Owner));
        var b = await factory.CreateWorkspaceAsync(members: (ownerB, WorkspaceRole.Owner));
        using var clientA = factory.CreateClientFor(ownerA);
        using var clientB = factory.CreateClientFor(ownerB);
        var imageOfA = await clientA.UploadImageAsync(a.Id, altText: "Zdjęcie A");

        // Through B's routes the image does not exist.
        using (var read = await clientB.GetAsync(Media(b.Id, imageOfA.Id), Ct))
        {
            read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (var change = await clientB.PutAsJsonAsync(Media(b.Id, imageOfA.Id), new { altText = "Przejęte" }, Ct))
        {
            change.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (var delete = await clientB.DeleteAsync(Media(b.Id, imageOfA.Id), Ct))
        {
            delete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // Through A's routes B is not a member.
        using (var foreignRoute = await clientB.DeleteAsync(Media(a.Id, imageOfA.Id), Ct))
        {
            foreignRoute.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Not as a cover of B's recipe either.
        var categoryB = await clientB.CreateCategoryAsync(b.Id);
        var recipeB = await clientB.CreateRecipeAsync(b.Id);
        var current = await clientB.GetRecipeAsync(b.Id, recipeB);
        using (var cover = await clientB.PutAsJsonAsync(Recipe(b.Id, recipeB), CompleteBody(current, categoryB, coverImageId: imageOfA.Id), Ct))
        {
            (await cover.ErrorAsync(HttpStatusCode.BadRequest)).Code.ShouldBe(ContentErrors.CoverImageInvalid);
        }

        (await clientB.GetRecipeAsync(b.Id, recipeB)).CoverImage.ShouldBeNull();
        var unchanged = (await clientA.GetFromJsonAsync<MediaAssetDto>(Media(a.Id, imageOfA.Id), TestJson.Options, Ct)).ShouldNotBeNull();
        unchanged.AltText.ShouldBe("Zdjęcie A");
        (await FilesAsync(a.Id, imageOfA.Id)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Publish_NeedsCoverWithAltText()
    {
        var (workspaceId, client) = await OwnerAsync();
        var categoryId = await client.CreateCategoryAsync(workspaceId);
        var id = await client.CreateRecipeAsync(workspaceId);
        using (var saved = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(await client.GetRecipeAsync(workspaceId, id), categoryId), Ct))
        {
            saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await AssertIncompleteAsync(client, workspaceId, id, "Dodaj zdjęcie główne.");

        var image = await client.UploadImageAsync(workspaceId, altText: null);
        using (var withCover = await client.PutAsJsonAsync(
                   Recipe(workspaceId, id),
                   CompleteBody(await client.GetRecipeAsync(workspaceId, id), categoryId, coverImageId: image.Id),
                   Ct))
        {
            withCover.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await AssertIncompleteAsync(client, workspaceId, id, "Dodaj tekst alternatywny zdjęcia głównego.");

        using (var described = await client.PutAsJsonAsync(Media(workspaceId, image.Id), new { altText = "Żurek w misce" }, Ct))
        {
            described.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var published = await client.PostAsJsonAsync(Recipe(workspaceId, id, "publish"), new { }, Ct);
        published.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Recipe_ReturnsCoverWithVariants_ListReturnsThumbnail()
    {
        var (workspaceId, client) = await OwnerAsync();
        var (id, _) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true);

        var recipe = await client.GetRecipeAsync(workspaceId, id);
        var cover = recipe.CoverImage.ShouldNotBeNull();
        cover.AltText.ShouldBe("Żurek w glinianej misce");
        cover.Variants.Select(v => v.Width).ShouldBe([400, 600]);
        cover.Variants.ShouldAllBe(v => v.Url.StartsWith(MediaContainer().Uri.ToString(), StringComparison.Ordinal));

        var list = await client.GetFromJsonAsync<PagedResult<RecipeListItemDto>>(Recipes(workspaceId), TestJson.Options, Ct);
        var thumbnail = list!.Items.Single(r => r.Id == id).Thumbnail.ShouldNotBeNull();
        thumbnail.ShouldBe(cover.Variants[0]);
        (thumbnail.Width, thumbnail.Height).ShouldBe((400, 267));
    }

    [Fact]
    public async Task RecipePublishedBeforeCovers_CanBeReadEditedAndUnpublished()
    {
        var (workspaceId, client) = await OwnerAsync();
        var (id, categoryId) = await client.CreateCompleteRecipeAsync(workspaceId, publish: true);

        // As published in 005a: no cover in the database.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE content.content_items SET cover_image_id = NULL WHERE id = {id}", Ct);
        }

        var recipe = await client.GetRecipeAsync(workspaceId, id);
        recipe.CoverImage.ShouldBeNull();
        recipe.Status.ShouldBe(ContentPublicationState.Published);
        var list = await client.GetFromJsonAsync<PagedResult<RecipeListItemDto>>(Recipes(workspaceId), TestJson.Options, Ct);
        list!.Items.Single(r => r.Id == id).Thumbnail.ShouldBeNull();

        using (var edited = await client.PutAsJsonAsync(Recipe(workspaceId, id), CompleteBody(recipe, categoryId, title: "Żurek poprawiony"), Ct))
        {
            edited.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var unpublished = await client.PostAsync(Recipe(workspaceId, id, "unpublish"), null, Ct);
        unpublished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetRecipeAsync(workspaceId, id)).Status.ShouldBe(ContentPublicationState.Draft);
    }

    /// <param name="message">The translated message of the missing cover (Polish by default).</param>
    private static async Task AssertIncompleteAsync(HttpClient client, Guid workspaceId, Guid id, string message)
    {
        using var response = await client.PostAsJsonAsync(Recipe(workspaceId, id, "publish"), new { }, Ct);
        var error = await response.ErrorAsync(HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ContentErrors.RecipeIncomplete);
        error.Errors.ShouldNotBeNull().Keys.ShouldBe([ContentItem.CoverImageField]);
        error.Errors[ContentItem.CoverImageField].ShouldBe([message]);
    }

    private async Task<(Guid WorkspaceId, HttpClient Client)> OwnerAsync()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        return (workspace.Id, factory.CreateClientFor(owner));
    }

    private BlobContainerClient MediaContainer()
        => new BlobServiceClient(factory.MediaConnectionString).GetBlobContainerClient(MostApiFactory.MediaContainerName);

    private async Task<List<string>> FilesAsync(Guid workspaceId, Guid? assetId = null)
    {
        var names = new List<string>();
        var prefix = assetId is null ? $"{workspaceId:D}/" : $"{workspaceId:D}/{assetId:D}/";
        await foreach (var blob in MediaContainer().GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, cancellationToken: Ct))
        {
            names.Add(blob.Name);
        }

        return names;
    }

    private async Task AssertNoFilesAsync(Guid workspaceId)
        => (await FilesAsync(workspaceId)).ShouldBeEmpty();
}
