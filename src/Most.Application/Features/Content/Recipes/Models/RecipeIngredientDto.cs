namespace Most.Application.Features.Content.Recipes.Models;

public sealed record RecipeIngredientDto(Guid Key, decimal? Quantity, string? Unit, string Name, string? Note, string? Group);
