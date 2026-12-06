using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>
/// One action at the stove (cook mode shows one step per screen); part of <see cref="RecipeDetails"/>.
/// </summary>
public sealed class RecipeStep
{
    public const int TextMaxLength = 2000;
    public const int TimerMaxSeconds = 86_400;
    public const int TimerLabelMaxLength = 40;
    public const int MaxIngredientKeys = 20;

    public string Text { get; private set; } = null!;
    public int? TimerSeconds { get; private set; }

    /// <summary>The timer's name in cook mode, e.g. "boiling the sausage"; the front shows "Step N" without it.</summary>
    public string? TimerLabel { get; private set; }

    /// <summary>Keys of the ingredients needed in this step, each an existing ingredient of the recipe, no repeats.</summary>
    public IReadOnlyList<Guid> IngredientKeys { get; private set; } = [];

    private RecipeStep() { } // EF Core

    /// <param name="ingredientKeys">Keys of the recipe's ingredients after this change.</param>
    /// <param name="removedKeys">Keys of ingredients removed by this change; dropped from the step without an error.</param>
    internal static RecipeStep Create(RecipeStepData data, IReadOnlySet<Guid> ingredientKeys, IReadOnlySet<Guid> removedKeys)
    {
        var text = data.Text?.Trim() ?? string.Empty;
        if (text.Length is < 1 or > TextMaxLength)
        {
            throw new DomainException(ContentErrors.StepTextLength, new { MinLength = 1, MaxLength = TextMaxLength });
        }

        if (data.TimerSeconds is < 1 or > TimerMaxSeconds)
        {
            throw new DomainException(ContentErrors.StepTimerInvalid, new { From = 1, To = TimerMaxSeconds });
        }

        var keys = new List<Guid>();
        foreach (var key in data.IngredientKeys ?? [])
        {
            if (removedKeys.Contains(key))
            {
                continue;
            }

            if (!ingredientKeys.Contains(key))
            {
                throw new DomainException(ContentErrors.StepIngredientUnknown);
            }

            if (keys.Contains(key))
            {
                throw new DomainException(ContentErrors.StepIngredientDuplicate);
            }

            keys.Add(key);
        }

        if (keys.Count > MaxIngredientKeys)
        {
            throw new DomainException(ContentErrors.StepIngredientsTooMany);
        }

        return new RecipeStep
        {
            Text = text,
            TimerSeconds = data.TimerSeconds,
            TimerLabel = RecipeIngredient.Optional(data.TimerLabel, TimerLabelMaxLength, ContentErrors.StepTimerLabelTooLong),
            IngredientKeys = keys
        };
    }
}
