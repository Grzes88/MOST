namespace Most.Core.Entities.Content;

/// <param name="IngredientKeys">"Needed in this step": keys of the recipe's ingredients, in display order.</param>
public sealed record RecipeStepData(
    string Text,
    int? TimerSeconds,
    string? TimerLabel,
    IReadOnlyList<Guid>? IngredientKeys);
