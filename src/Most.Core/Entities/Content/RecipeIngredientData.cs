namespace Most.Core.Entities.Content;

/// <param name="Key">
/// The ingredient's stable id in the recipe. Keep it for an existing ingredient; leave it empty for a new one
/// (the server assigns it) or set a new one, so steps saved together with it can refer to it.
/// </param>
/// <param name="Quantity">A number for scaling servings, or none (e.g. "to taste").</param>
public sealed record RecipeIngredientData(
    Guid? Key,
    decimal? Quantity,
    string? Unit,
    string Name,
    string? Note,
    string? Group);
