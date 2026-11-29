using Microsoft.AspNetCore.Http;
using Most.Infrastructure.Localization;

namespace Most.UnitTests.Infrastructure;

public sealed class AcceptLanguageCultureProviderTests
{
    private readonly AcceptLanguageCultureProvider _provider = new(new LanguageOptions
    {
        SupportedCultures = ["pl", "en"],
        DefaultCulture = "pl",
        FallbackCulture = "en"
    });

    [Theory]
    [InlineData("pl", "pl")]
    [InlineData("en", "en")]
    [InlineData("pl-PL", "pl")]
    [InlineData("en-GB,en;q=0.9", "en")]
    [InlineData("de-DE,de;q=0.9", "en")]
    [InlineData("de;q=0.9,pl;q=0.8", "pl")]
    [InlineData("pl;q=0.3,en;q=0.7", "en")]
    [InlineData("*", "en")]
    public async Task AcceptLanguage_IsResolvedWithFallbackChain(string header, string expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = header;

        var result = await _provider.DetermineProviderCultureResult(context);

        result.ShouldNotBeNull();
        result.UICultures.ShouldHaveSingleItem().Value.ShouldBe(expected);
    }

    [Fact]
    public async Task MissingHeader_LeavesDefaultCulture()
        => (await _provider.DetermineProviderCultureResult(new DefaultHttpContext())).ShouldBeNull();
}
