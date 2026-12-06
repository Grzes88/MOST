using FluentValidation;
using Most.Core.Entities.Content;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Recipes;

/// <summary>Same limits as <see cref="RecipeDetails"/>; a draft may leave everything empty.</summary>
public sealed class RecipeDetailsDataValidator : AbstractValidator<RecipeDetailsData>
{
    public RecipeDetailsDataValidator()
    {
        RuleFor(x => x.Servings)
            .InclusiveBetween(RecipeDetails.MinServings, RecipeDetails.MaxServings).WithErrorCode(ContentErrors.ServingsInvalid);
        RuleFor(x => x.PrepMinutes)
            .InclusiveBetween(0, RecipeDetails.MaxPrepMinutes).WithErrorCode(ContentErrors.PrepMinutesInvalid);
        RuleFor(x => x.CookMinutes)
            .InclusiveBetween(0, RecipeDetails.MaxCookMinutes).WithErrorCode(ContentErrors.CookMinutesInvalid);
        RuleFor(x => x.Difficulty)
            .IsInEnum().WithErrorCode(ContentErrors.DifficultyInvalid);
        RuleFor(x => x.Tip)
            .MaximumLength(RecipeDetails.TipMaxLength).WithErrorCode(ContentErrors.TipTooLong);

        RuleFor(x => x.Ingredients)
            .Must(i => i is null || i.Count <= RecipeDetails.MaxIngredients).WithErrorCode(ContentErrors.IngredientsTooMany)
            .Must(HaveDistinctKeys).WithErrorCode(ContentErrors.IngredientKeyDuplicate);
        RuleForEach(x => x.Ingredients)
            .SetValidator(new RecipeIngredientDataValidator());

        RuleFor(x => x.Steps)
            .Must(s => s is null || s.Count <= RecipeDetails.MaxSteps).WithErrorCode(ContentErrors.StepsTooMany);
        RuleForEach(x => x.Steps)
            .SetValidator(new RecipeStepDataValidator());
    }

    private static bool HaveDistinctKeys(IReadOnlyList<RecipeIngredientData>? ingredients)
    {
        var keys = (ingredients ?? [])
            .Where(i => i.Key is { } key && key != Guid.Empty)
            .Select(i => i.Key!.Value)
            .ToList();

        return keys.Distinct().Count() == keys.Count;
    }
}
