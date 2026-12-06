using Most.Core.Enums;

namespace Most.Application.Features.Content.Recipes.Models;

public sealed record RecipeDetailsDto(
    int? Servings,
    int? PrepMinutes,
    int? CookMinutes,
    Difficulty? Difficulty,
    string? Tip,
    IReadOnlyList<RecipeIngredientDto> Ingredients,
    IReadOnlyList<RecipeStepDto> Steps);
