using Most.Core.Common;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>One line of a recipe's ingredient list; part of <see cref="RecipeDetails"/> (stored as JSON).</summary>
public sealed class RecipeIngredient
{
    public const int NameMaxLength = 100;
    public const int UnitMaxLength = 20;
    public const int NoteMaxLength = 100;
    public const int GroupMaxLength = 40;

    /// <summary>Stable within the recipe: does not change on edits or reordering. Steps refer to it.</summary>
    public Guid Key { get; private set; }
    public decimal? Quantity { get; private set; }
    public string? Unit { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Note { get; private set; }

    /// <summary>A heading on the ingredient list, e.g. "Dough" or "Cream".</summary>
    public string? Group { get; private set; }

    private RecipeIngredient() { } // EF Core

    internal static RecipeIngredient Create(Guid key, RecipeIngredientData data)
    {
        var name = data.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > NameMaxLength)
        {
            throw new DomainException(ContentErrors.IngredientNameLength, new { MinLength = 1, MaxLength = NameMaxLength });
        }

        if (data.Quantity is <= 0)
        {
            throw new DomainException(ContentErrors.IngredientQuantityInvalid);
        }

        return new RecipeIngredient
        {
            Key = key,
            Quantity = data.Quantity,
            Unit = Optional(data.Unit, UnitMaxLength, ContentErrors.IngredientUnitTooLong),
            Name = name,
            Note = Optional(data.Note, NoteMaxLength, ContentErrors.IngredientNoteTooLong),
            Group = Optional(data.Group, GroupMaxLength, ContentErrors.IngredientGroupTooLong)
        };
    }

    internal static string? Optional(string? value, int maxLength, string code)
    {
        if (value.IsNotSet())
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : throw new DomainException(code, new { MaxLength = maxLength });
    }
}
