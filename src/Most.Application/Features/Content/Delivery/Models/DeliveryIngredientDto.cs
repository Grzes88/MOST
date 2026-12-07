using System.Globalization;
using Most.Core.Entities.Content;

namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>
/// An ingredient as data (cook mode scales <see cref="Quantity"/> to the chosen servings and shows the ingredients
/// of a step by <see cref="Key"/>) and as <see cref="Text"/> to display for the base servings.
/// </summary>
public sealed record DeliveryIngredientDto(
    Guid Key,
    decimal? Quantity,
    string? Unit,
    string Name,
    string? Note,
    string? Group,
    string Text)
{
    public static IReadOnlyList<DeliveryIngredientDto> ListFrom(IEnumerable<RecipeIngredient> ingredients, CultureInfo culture)
        => [.. ingredients.Select(i => new DeliveryIngredientDto(
            i.Key,
            i.Quantity,
            i.Unit,
            i.Name,
            i.Note,
            i.Group,
            DeliveryFormat.IngredientText(i.Quantity, i.Unit, i.Name, i.Note, culture)))];
}
