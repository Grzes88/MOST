using Most.Core.Entities.Workspaces;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Workspaces;

public sealed class WorkspaceSiteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_HasDefaults()
    {
        var site = WorkspaceSite.Create(Guid.NewGuid(), " Rondelek ", Now);

        site.DisplayName.ShouldBe("Rondelek");
        site.AccentColor.ShouldBe(WorkspaceSite.DefaultAccentColor);
        site.SocialLinks.ShouldBe(SiteSocialLinks.None);
        site.Domain.ShouldBeNull();
        WorkspaceSite.HasEnoughContrast(WorkspaceSite.DefaultAccentColor).ShouldBeTrue();
    }

    [Theory]
    [InlineData("#FFFFFF", 1.0)]
    [InlineData("#000000", 21.0)]
    [InlineData("#C2410C", 5.18)]
    [InlineData("#1F5C43", 7.86)]
    [InlineData("#767676", 4.54)]
    public void ContrastWithWhite_FollowsWcag(string color, double expected)
        => WorkspaceSite.ContrastWithWhite(color).ShouldBe(expected, 0.01);

    [Theory]
    [InlineData("#767676", true)] // the lightest grey with 4.5:1
    [InlineData("#777777", false)]
    [InlineData("#FFD700", false)]
    [InlineData("#C2410C", true)]
    public void HasEnoughContrast_RequiresAtLeast4Point5(string color, bool expected)
        => WorkspaceSite.HasEnoughContrast(color).ShouldBe(expected);

    [Theory]
    [InlineData("C2410C")]
    [InlineData("#C2410")]
    [InlineData("#C2410CFF")]
    [InlineData("#GGGGGG")]
    [InlineData("red")]
    [InlineData("")]
    public void Update_RejectsAColorThatIsNotRrggbb(string color)
        => Should.Throw<DomainException>(() => Update(accentColor: color)).Code.ShouldBe(WorkspacesErrors.SiteAccentColorInvalid);

    [Fact]
    public void Update_RejectsALowContrastColor()
        => Should.Throw<DomainException>(() => Update(accentColor: "#ffd700")).Code.ShouldBe(WorkspacesErrors.SiteAccentContrastTooLow);

    [Fact]
    public void Update_NormalizesAndTrims()
    {
        var site = Update(
            accentColor: " #c2410c ",
            tagline: "  ",
            email: " kontakt@rondelek.test ",
            social: new SiteSocialLinks(Instagram: " https://www.instagram.com/rondelek ", TikTok: ""));

        site.AccentColor.ShouldBe("#C2410C");
        site.Tagline.ShouldBeNull();
        site.ContactEmail.ShouldBe("kontakt@rondelek.test");
        site.InstagramUrl.ShouldBe("https://www.instagram.com/rondelek");
        site.TikTokUrl.ShouldBeNull();
    }

    [Theory]
    [InlineData("https://www.youtube.com/@rondelek")]
    [InlineData("https://youtube.com/@rondelek")]
    [InlineData("https://m.youtube.com/@rondelek")]
    [InlineData("https://youtu.be/abc")]
    public void YouTube_AcceptsItsOwnDomains(string url)
        => SocialPlatform.YouTube.IsValidLink(url).ShouldBeTrue();

    [Theory]
    [InlineData("http://www.youtube.com/@rondelek")] // not https
    [InlineData("https://youtube.com.evil.test/@rondelek")]
    [InlineData("https://evilyoutube.com/@rondelek")]
    [InlineData("https://evil.test/?next=https://youtube.com")]
    [InlineData("https://user:pass@youtube.com/@rondelek")]
    [InlineData("https://youtube.com:8443/@rondelek")]
    [InlineData("javascript:alert(1)")]
    [InlineData("//youtube.com/@rondelek")]
    [InlineData("youtube.com/@rondelek")]
    [InlineData("https://instagram.com/rondelek")] // another platform
    public void YouTube_RejectsEverythingElse(string url)
        => SocialPlatform.YouTube.IsValidLink(url).ShouldBeFalse();

    [Theory]
    [InlineData("https://pl.pinterest.com/rondelek")]
    [InlineData("https://pin.it/abc")]
    [InlineData("https://www.facebook.com/rondelek")]
    [InlineData("https://fb.com/rondelek")]
    [InlineData("https://www.tiktok.com/@rondelek")]
    [InlineData("https://www.instagram.com/rondelek")]
    public void OtherPlatforms_AcceptTheirDomains(string url)
    {
        var platforms = new[] { SocialPlatform.Pinterest, SocialPlatform.Facebook, SocialPlatform.TikTok, SocialPlatform.Instagram };
        platforms.Count(p => p.IsValidLink(url)).ShouldBe(1);
    }

    [Fact]
    public void Update_RejectsASocialLinkOutsideThePlatform()
        => Should.Throw<DomainException>(() => Update(social: new SiteSocialLinks(Facebook: "https://example.com/rondelek")))
            .Code.ShouldBe(WorkspacesErrors.SiteSocialLinkInvalid);

    [Fact]
    public void Update_RejectsTextsOverTheirLimits()
    {
        Should.Throw<DomainException>(() => Update(name: new string('a', 81))).Code.ShouldBe(WorkspacesErrors.SiteNameTooLong);
        Should.Throw<DomainException>(() => Update(name: " ")).Code.ShouldBe(WorkspacesErrors.SiteNameRequired);
        Should.Throw<DomainException>(() => Update(tagline: new string('a', 161))).Code.ShouldBe(WorkspacesErrors.SiteTaglineTooLong);
        Should.Throw<DomainException>(() => Update(about: new string('a', 20_001))).Code.ShouldBe(WorkspacesErrors.SiteAboutTooLong);
        Should.Throw<DomainException>(() => Update(privacy: new string('a', 40_001))).Code.ShouldBe(WorkspacesErrors.SitePrivacyPolicyTooLong);
    }

    [Theory]
    [InlineData(" Rondelek.GoodPages.EU. ", "rondelek.goodpages.eu")]
    [InlineData("blog.example.com", "blog.example.com")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ChangeDomain_NormalizesOrRemoves(string? domain, string? expected)
    {
        var site = WorkspaceSite.Create(Guid.NewGuid(), "Rondelek", Now);

        site.ChangeDomain(domain, Now);

        site.Domain.ShouldBe(expected);
    }

    [Theory]
    [InlineData("https://rondelek.goodpages.eu")]
    [InlineData("rondelek.goodpages.eu/")]
    [InlineData("rondelek.goodpages.eu:443")]
    [InlineData("localhost")]
    [InlineData("-rondelek.goodpages.eu")]
    [InlineData("rondelek..eu")]
    [InlineData("rondelek.goodpages.123")]
    public void ChangeDomain_RejectsAnythingButAHostName(string domain)
        => Should.Throw<DomainException>(() => WorkspaceSite.Create(Guid.NewGuid(), "Rondelek", Now).ChangeDomain(domain, Now))
            .Code.ShouldBe(WorkspacesErrors.SiteDomainInvalid);

    private static WorkspaceSite Update(
        string name = "Rondelek",
        string? tagline = null,
        string accentColor = WorkspaceSite.DefaultAccentColor,
        string? email = null,
        SiteSocialLinks? social = null,
        string? about = null,
        string? privacy = null)
    {
        var site = WorkspaceSite.Create(Guid.NewGuid(), "Rondelek", Now);
        site.Update(name, tagline, accentColor, email, social ?? SiteSocialLinks.None, about, privacy, Now);
        return site;
    }
}
