using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>
/// The recipe part of a <see cref="ContentItem"/>, stored as one JSON document so the order of ingredients
/// and steps is kept. Replaced as a whole on every change; ingredient keys survive the replacement.
/// </summary>
public sealed class RecipeDetails
{
    public const int MinServings = 1;
    public const int MaxServings = 50;
    public const int MaxPrepMinutes = 1440;
    public const int MaxCookMinutes = 2880;
    public const int TipMaxLength = 1000;
    public const int MaxIngredients = 60;
    public const int MaxSteps = 40;

    /// <summary>Base servings; the front scales ingredient quantities from them.</summary>
    public int? Servings { get; private set; }
    public int? PrepMinutes { get; private set; }
    public int? CookMinutes { get; private set; }
    public Difficulty? Difficulty { get; private set; }
    public string? Tip { get; private set; }
    private List<RecipeIngredient> _ingredients = [];
    private List<RecipeStep> _steps = [];

    public IReadOnlyList<RecipeIngredient> Ingredients => _ingredients;
    public IReadOnlyList<RecipeStep> Steps => _steps;

    private RecipeDetails() { } // EF Core

    public static RecipeDetails Empty() => Create(RecipeDetailsData.Empty, previous: null);

    /// <summary>
    /// Builds the recipe from <paramref name="data"/>. An ingredient keeps the key it comes with; one without
    /// a key gets a new one. Keys of ingredients that were in <paramref name="previous"/> and are gone now
    /// are removed from the steps; any other key in a step must be an ingredient of the recipe.
    /// </summary>
    public static RecipeDetails Create(RecipeDetailsData data, RecipeDetails? previous)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Servings is < MinServings or > MaxServings)
        {
            throw new DomainException(ContentErrors.ServingsInvalid, new { From = MinServings, To = MaxServings });
        }

        if (data.PrepMinutes is < 0 or > MaxPrepMinutes)
        {
            throw new DomainException(ContentErrors.PrepMinutesInvalid, new { From = 0, To = MaxPrepMinutes });
        }

        if (data.CookMinutes is < 0 or > MaxCookMinutes)
        {
            throw new DomainException(ContentErrors.CookMinutesInvalid, new { From = 0, To = MaxCookMinutes });
        }

        if (data.Difficulty is { } difficulty && !Enum.IsDefined(difficulty))
        {
            throw new DomainException(ContentErrors.DifficultyInvalid);
        }

        var ingredients = CreateIngredients(data.Ingredients ?? []);
        var keys = ingredients.Select(i => i.Key).ToHashSet();
        var removed = (previous?.Ingredients ?? []).Select(i => i.Key).Where(k => !keys.Contains(k)).ToHashSet();

        var stepData = data.Steps ?? [];
        if (stepData.Count > MaxSteps)
        {
            throw new DomainException(ContentErrors.StepsTooMany, new { Max = MaxSteps });
        }

        return new RecipeDetails
        {
            Servings = data.Servings,
            PrepMinutes = data.PrepMinutes,
            CookMinutes = data.CookMinutes,
            Difficulty = data.Difficulty,
            Tip = RecipeIngredient.Optional(data.Tip, TipMaxLength, ContentErrors.TipTooLong),
            _ingredients = ingredients,
            _steps = [.. stepData.Select(s => RecipeStep.Create(s, keys, removed))]
        };
    }

    /// <summary>What the recipe part lacks for publication: field path → message code.</summary>
    public IEnumerable<KeyValuePair<string, string>> MissingForPublication()
    {
        if (Servings is null)
        {
            yield return new("recipe.servings", ContentErrors.ServingsRequired);
        }

        if (Ingredients.Count == 0)
        {
            yield return new("recipe.ingredients", ContentErrors.IngredientsRequired);
        }

        if (Steps.Count == 0)
        {
            yield return new("recipe.steps", ContentErrors.StepsRequired);
        }
    }

    private static List<RecipeIngredient> CreateIngredients(IReadOnlyList<RecipeIngredientData> data)
    {
        if (data.Count > MaxIngredients)
        {
            throw new DomainException(ContentErrors.IngredientsTooMany, new { Max = MaxIngredients });
        }

        var ingredients = new List<RecipeIngredient>(data.Count);
        var keys = new HashSet<Guid>();
        foreach (var ingredient in data)
        {
            var key = ingredient.Key is { } given && given != Guid.Empty ? given : Guid.CreateVersion7();
            if (!keys.Add(key))
            {
                throw new DomainException(ContentErrors.IngredientKeyDuplicate);
            }

            ingredients.Add(RecipeIngredient.Create(key, ingredient));
        }

        return ingredients;
    }
}
