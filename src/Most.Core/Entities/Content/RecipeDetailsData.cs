using Most.Core.Enums;

namespace Most.Core.Entities.Content;

/// <summary>The recipe part of a content item as written by the panel; a draft may leave most of it empty.</summary>
public sealed record RecipeDetailsData(
    int? Servings,
    int? PrepMinutes,
    int? CookMinutes,
    Difficulty? Difficulty,
    string? Tip,
    IReadOnlyList<RecipeIngredientData>? Ingredients,
    IReadOnlyList<RecipeStepData>? Steps)
{
    public static RecipeDetailsData Empty { get; } = new(null, null, null, null, null, [], []);
}
