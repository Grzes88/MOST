using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Most.Core.Errors;
using Most.Infrastructure.Localization;

namespace Most.UnitTests.Infrastructure;

public sealed class MessageLocalizerTests
{
    private readonly MessageLocalizer _localizer = new(NullLogger<MessageLocalizer>.Instance);

    [Theory]
    [InlineData("pl", "Dane są niepoprawne.")]
    [InlineData("en", "The submitted data is invalid.")]
    public void Localize_ReturnsTextInCurrentUiCulture(string culture, string expected)
    {
        using var _ = new CultureScope(culture);

        _localizer.Localize(CommonErrors.ValidationFailed).ShouldBe(expected);
    }

    [Fact]
    public void Localize_FillsPlaceholders()
    {
        using var _ = new CultureScope("en");

        var text = _localizer.Localize(
            CommonErrors.PageSizeInvalid,
            new Dictionary<string, object?> { ["From"] = 1, ["To"] = 100 });

        text.ShouldBe("The page size must be between 1 and 100.");
    }

    [Fact]
    public void Localize_TranslatesMessageCodeArguments()
    {
        using var _ = new CultureScope("pl");

        var text = _localizer.Localize(
            CommonErrors.NotFound,
            new Dictionary<string, object?> { ["Resource"] = new MessageCode(CommonErrors.Duplicate), ["Key"] = 5 });

        text.ShouldBe("Nie znaleziono obiektu „Obiekt o podanych danych już istnieje.” o identyfikatorze 5.");
    }

    [Fact]
    public void Localize_LeavesUnknownPlaceholdersUntouched()
    {
        using var _ = new CultureScope("en");

        _localizer.Localize(CommonErrors.PageSizeInvalid, new Dictionary<string, object?> { ["From"] = 1 })
            .ShouldBe("The page size must be between 1 and {To}.");
    }

    [Fact]
    public void Localize_FormatsNumbersInCurrentCulture()
    {
        using var _ = new CultureScope("pl");

        _localizer.Localize(CommonErrors.PageInvalid, new Dictionary<string, object?> { ["ComparisonValue"] = 1.5 })
            .ShouldBe("Numer strony musi być większy niż 1,5.");
    }

    [Fact]
    public void Localize_UnknownCode_ReturnsCode()
        => _localizer.Localize("common.does_not_exist").ShouldBe("common.does_not_exist");

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

        public CultureScope(string name)
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
        }
    }
}
