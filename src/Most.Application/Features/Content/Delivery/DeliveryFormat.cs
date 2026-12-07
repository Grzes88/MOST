using System.Globalization;
using System.Text;
using Most.Core.Common;

namespace Most.Application.Features.Content.Delivery;

/// <summary>Values the Delivery API computes for fronts: ISO 8601 durations and ingredient lines as text.</summary>
public static class DeliveryFormat
{
    /// <summary>
    /// Minutes as an ISO 8601 duration (schema.org <c>prepTime</c>, <c>cookTime</c>, <c>totalTime</c>):
    /// 30 → <c>PT30M</c>, 90 → <c>PT1H30M</c>, 120 → <c>PT2H</c>, 0 → <c>PT0M</c>; empty stays empty.
    /// </summary>
    public static string? IsoDuration(int? minutes)
    {
        if (minutes is not { } total || total < 0)
        {
            return null;
        }

        var hours = total / 60;
        var rest = total % 60;
        var builder = new StringBuilder("PT");
        if (hours > 0)
        {
            builder.Append(hours.ToString(CultureInfo.InvariantCulture)).Append('H');
        }

        if (rest > 0 || hours == 0)
        {
            builder.Append(rest.ToString(CultureInfo.InvariantCulture)).Append('M');
        }

        return builder.ToString();
    }

    /// <summary>Preparation and cooking together; empty only when both are empty.</summary>
    public static int? TotalMinutes(int? prepMinutes, int? cookMinutes)
        => prepMinutes is null && cookMinutes is null ? null : (prepMinutes ?? 0) + (cookMinutes ?? 0);

    /// <summary>
    /// One ingredient line to display (schema.org <c>recipeIngredient</c>), numbers written in the workspace's
    /// language: <c>0,5 kg Mąka (tortowa)</c>, <c>Sól (do smaku)</c>.
    /// </summary>
    public static string IngredientText(decimal? quantity, string? unit, string name, string? note, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        var parts = new List<string>(3);
        if (quantity is { } value)
        {
            parts.Add(value.ToString("0.###", culture));
        }

        if (unit.IsSet())
        {
            parts.Add(unit);
        }

        parts.Add(name);
        var text = string.Join(' ', parts);

        return note.IsNotSet() ? text : $"{text} ({note})";
    }

    /// <summary>The culture of a workspace language (e.g. <c>pl</c>); unknown names fall back to the invariant culture.</summary>
    public static CultureInfo Culture(string? language)
    {
        try
        {
            return language.IsNotSet() ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
