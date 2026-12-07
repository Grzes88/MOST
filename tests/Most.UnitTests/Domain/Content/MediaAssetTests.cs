using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Content;

public sealed class MediaAssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid WorkspaceId = Guid.CreateVersion7();
    private static readonly Guid Author = Guid.CreateVersion7();

    [Fact]
    public void Create_SetsBlobPathFromWorkspaceAndId()
    {
        var asset = MediaAsset.Create(WorkspaceId, Author, "image/jpeg", 1200, 800, 250_000, "  Żurek w misce  ", Now);

        asset.BlobPath.ShouldBe($"{WorkspaceId:D}/{asset.Id:D}");
        asset.AltText.ShouldBe("Żurek w misce");
        (asset.Width, asset.Height, asset.SizeBytes, asset.CreatedAt, asset.CreatedBy).ShouldBe((1200, 800, 250_000L, Now, Author));
    }

    [Theory]
    [InlineData(3000, 2000, new[] { 400, 800, 1600 })]
    [InlineData(1600, 900, new[] { 400, 800, 1600 })]
    [InlineData(1000, 1000, new[] { 400, 800, 1000 })]
    [InlineData(600, 400, new[] { 400, 600 })]
    [InlineData(400, 300, new[] { 400 })]
    [InlineData(300, 200, new[] { 300 })]
    public void VariantsFor_NeverUpscales(int width, int height, int[] widths)
        => MediaAsset.VariantsFor(width, height).Select(v => v.Width).ShouldBe(widths);

    [Fact]
    public void VariantsFor_KeepsAspectRatio()
        => MediaAsset.VariantsFor(3000, 2000).Select(v => v.Height).ShouldBe([267, 533, 1067]);

    [Fact]
    public void AltText_EmptyIsNone_AndLimitedTo200()
    {
        var asset = MediaAsset.Create(WorkspaceId, Author, "image/png", 100, 100, 1_000, "Opis", Now);

        asset.ChangeAltText("   ");
        asset.AltText.ShouldBeNull();
        Should.Throw<DomainException>(() => asset.ChangeAltText(new string('x', 201))).Code.ShouldBe(ContentErrors.MediaAltTextTooLong);
    }

    [Fact]
    public void Create_RefusesTooManyPixels_AndTooLargeFiles()
    {
        Should.Throw<DomainException>(() => MediaAsset.Create(WorkspaceId, Author, "image/png", 8000, 6000, 1_000, null, Now))
            .Code.ShouldBe(ContentErrors.MediaTooManyPixels);
        Should.Throw<DomainException>(() => MediaAsset.Create(WorkspaceId, Author, "image/png", 100, 100, MediaAsset.MaxFileBytes + 1, null, Now))
            .Code.ShouldBe(ContentErrors.MediaTooLarge);
    }
}
