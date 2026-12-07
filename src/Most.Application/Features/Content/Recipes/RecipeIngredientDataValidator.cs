using FluentValidation;
using Most.Core.Entities.Content;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Recipes;

/// <summary>Same limits as <see cref="RecipeIngredient"/>.</summary>
public sealed class RecipeIngredientDataValidator : AbstractValidator<RecipeIngredientData>
{
    public RecipeIngredientDataValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(ContentErrors.IngredientNameLength)
            .MaximumLength(RecipeIngredient.NameMaxLength).WithErrorCode(ContentErrors.IngredientNameLength);
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithErrorCode(ContentErrors.IngredientQuantityInvalid);
        RuleFor(x => x.Unit)
            .MaximumLength(RecipeIngredient.UnitMaxLength).WithErrorCode(ContentErrors.IngredientUnitTooLong);
        RuleFor(x => x.Note)
            .MaximumLength(RecipeIngredient.NoteMaxLength).WithErrorCode(ContentErrors.IngredientNoteTooLong);
        RuleFor(x => x.Group)
            .MaximumLength(RecipeIngredient.GroupMaxLength).WithErrorCode(ContentErrors.IngredientGroupTooLong);
    }
}
