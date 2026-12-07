using Most.Core.Entities.Content;

namespace Most.UnitTests.Domain.Content;

public sealed class ContentSlugTests
{
    [Theory]
    [InlineData("Żurek z białą kiełbasą", "zurek-z-biala-kielbasa")]
    [InlineData("ą ć ę ł ń ó ś ź ż", "a-c-e-l-n-o-s-z-z")]
    [InlineData("Ą Ć Ę Ł Ń Ó Ś Ź Ż", "a-c-e-l-n-o-s-z-z")]
    [InlineData("Gołąbki — po staropolsku!", "golabki-po-staropolsku")]
    [InlineData("  Crème brûlée  ", "creme-brulee")]
    [InlineData("Ciasto 3-2-1", "ciasto-3-2-1")]
    [InlineData("Ser___i   szynka", "ser-i-szynka")]
    public void FromTitle_Transliterates(string title, string expected)
        => ContentSlug.FromTitle(title, ContentItem.SlugMaxLength, "recipe").ShouldBe(expected);

    [Fact]
    public void FromTitle_WithNothingLeft_UsesFallback()
        => ContentSlug.FromTitle("🍲 !!!", ContentItem.SlugMaxLength, "recipe").ShouldBe("recipe");

    [Fact]
    public void FromTitle_IsTruncatedWithoutTrailingHyphen()
    {
        var slug = ContentSlug.FromTitle("abcd efgh", 5, "recipe");

        slug.ShouldBe("abcd");
    }

    [Fact]
    public void MakeUnique_AddsNextFreeSuffix()
    {
        ContentSlug.MakeUnique("zupa", 120, new HashSet<string>()).ShouldBe("zupa");
        ContentSlug.MakeUnique("zupa", 120, new HashSet<string> { "zupa" }).ShouldBe("zupa-2");
        ContentSlug.MakeUnique("zupa", 120, new HashSet<string> { "zupa", "zupa-2", "zupa-3" }).ShouldBe("zupa-4");
    }

    [Fact]
    public void MakeUnique_ShortensBaseToFitSuffix()
    {
        var slug = new string('a', 120);

        var unique = ContentSlug.MakeUnique(slug, 120, new HashSet<string> { slug });

        unique.Length.ShouldBe(120);
        unique.ShouldEndWith("a-2");
    }

    [Theory]
    [InlineData("zupa", true)]
    [InlineData("zupa-2", true)]
    [InlineData("Zupa", false)]
    [InlineData("zupa--2", false)]
    [InlineData("-zupa", false)]
    [InlineData("żurek", false)]
    [InlineData("", false)]
    public void IsValid_ChecksPattern(string slug, bool expected)
        => ContentSlug.IsValid(slug, 120).ShouldBe(expected);
}
