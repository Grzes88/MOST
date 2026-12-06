namespace Most.Application.Features.Content.Recipes.Models;

public sealed record RecipeStepDto(string Text, int? TimerSeconds, string? TimerLabel, IReadOnlyList<Guid> IngredientKeys);
