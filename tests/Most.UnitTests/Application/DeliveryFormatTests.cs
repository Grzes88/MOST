using System.Globalization;
using Most.Application.Features.Content.Delivery;
using Most.Application.Features.Content.Delivery.Models;

namespace Most.UnitTests.Application;

public sealed class DeliveryFormatTests
{
    [Theory]
    [InlineData(0, "PT0M")]
    [InlineData(30, "PT30M")]
    [InlineData(60, "PT1H")]
    [InlineData(90, "PT1H30M")]
    [InlineData(1440, "PT24H")]
    [InlineData(null, null)]
    public void IsoDuration_WritesHoursAndMinutes(int? minutes, string? expected)
        => DeliveryFormat.IsoDuration(minutes).ShouldBe(expected);

    [Fact]
    public void Times_TotalIsPrepPlusCook_AndEmptyOnlyWithoutBoth()
    {
        DeliveryTimesDto.From(20, 40).ShouldBe(new DeliveryTimesDto(20, 40, 60, "PT20M", "PT40M", "PT1H"));
        DeliveryTimesDto.From(null, 15).ShouldBe(new DeliveryTimesDto(null, 15, 15, null, "PT15M", "PT15M"));
        DeliveryTimesDto.From(null, null).ShouldBe(new DeliveryTimesDto(null, null, null, null, null, null));
    }

    [Theory]
    [InlineData("pl", 0.5, "kg", "Mąka", "tortowa", "0,5 kg Mąka (tortowa)")]
    [InlineData("en", 0.5, "kg", "Flour", null, "0.5 kg Flour")]
    [InlineData("pl", 500.00, "ml", "Zakwas", null, "500 ml Zakwas")]
    [InlineData("pl", 4.0, null, "Jajka", null, "4 Jajka")]
    [InlineData("pl", null, null, "Sól", "do smaku", "Sól (do smaku)")]
    public void IngredientText_WritesQuantityInWorkspaceLanguage(
        string language, double? quantity, string? unit, string name, string? note, string expected)
        => DeliveryFormat.IngredientText((decimal?)quantity, unit, name, note, DeliveryFormat.Culture(language)).ShouldBe(expected);

    [Fact]
    public void Culture_UnknownLanguage_IsInvariant()
    {
        DeliveryFormat.Culture(null).ShouldBe(CultureInfo.InvariantCulture);
        DeliveryFormat.Culture("not a culture!").ShouldBe(CultureInfo.InvariantCulture);
    }

    [Fact]
    public void Seo_FallsBackToTitleAndSummary()
    {
        DeliverySeoDto.From(null, " ", "Żurek", "Kwaśna zupa.").ShouldBe(new DeliverySeoDto("Żurek", "Kwaśna zupa."));
        DeliverySeoDto.From("Żurek — przepis", "Opis", "Żurek", "Kwaśna zupa.").ShouldBe(new DeliverySeoDto("Żurek — przepis", "Opis"));
    }
}
