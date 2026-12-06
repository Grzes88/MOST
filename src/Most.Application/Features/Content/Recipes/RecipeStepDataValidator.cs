using FluentValidation;
using Most.Core.Entities.Content;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Recipes;

/// <summary>
/// Same limits as <see cref="RecipeStep"/>. Whether each key points to an ingredient is checked by the domain,
/// which knows the ingredients removed by the same save.
/// </summary>
public sealed class RecipeStepDataValidator : AbstractValidator<RecipeStepData>
{
    public RecipeStepDataValidator()
    {
        RuleFor(x => x.Text)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(ContentErrors.StepTextLength)
            .MaximumLength(RecipeStep.TextMaxLength).WithErrorCode(ContentErrors.StepTextLength);
        RuleFor(x => x.TimerSeconds)
            .InclusiveBetween(1, RecipeStep.TimerMaxSeconds).WithErrorCode(ContentErrors.StepTimerInvalid);
        RuleFor(x => x.TimerLabel)
            .MaximumLength(RecipeStep.TimerLabelMaxLength).WithErrorCode(ContentErrors.StepTimerLabelTooLong);
        RuleFor(x => x.IngredientKeys)
            .Must(keys => keys is null || keys.Count <= RecipeStep.MaxIngredientKeys)
            .WithErrorCode(ContentErrors.StepIngredientsTooMany)
            .Must(keys => keys is null || keys.Distinct().Count() == keys.Count)
            .WithErrorCode(ContentErrors.StepIngredientDuplicate);
    }
}
