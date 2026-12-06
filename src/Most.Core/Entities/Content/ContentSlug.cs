using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Most.Core.Entities.Content;

/// <summary>
/// Slugs of content and categories: a–z, 0–9 and single hyphens. Built from a title by transliteration
/// (Polish letters included); on a collision a suffix <c>-2</c>, <c>-3</c>… is added.
/// </summary>
public static partial class ContentSlug
{
    private static readonly Dictionary<char, string> Transliterations = new()
    {
        ['ą'] = "a", ['ć'] = "c", ['ę'] = "e", ['ł'] = "l", ['ń'] = "n",
        ['ó'] = "o", ['ś'] = "s", ['ź'] = "z", ['ż'] = "z",
        ['ß'] = "ss", ['æ'] = "ae", ['ø'] = "o", ['œ'] = "oe", ['đ'] = "d"
    };

    public static string Normalize(string? slug) => slug?.Trim().ToLowerInvariant() ?? string.Empty;

    public static bool IsValid(string slug, int maxLength)
        => slug.Length > 0 && slug.Length <= maxLength && Pattern().IsMatch(slug);

    /// <summary>
    /// Turns a title into a slug, e.g. <c>Żurek z białą kiełbasą</c> → <c>zurek-z-biala-kielbasa</c>.
    /// Returns <paramref name="fallback"/> when nothing of the title is left (e.g. only emoji).
    /// </summary>
    public static string FromTitle(string title, int maxLength, string fallback)
    {
        var transliterated = new StringBuilder(title.Length);
        foreach (var c in title.ToLowerInvariant())
        {
            if (Transliterations.TryGetValue(c, out var replacement))
            {
                transliterated.Append(replacement);
            }
            else
            {
                transliterated.Append(c);
            }
        }

        // Other accented letters (é, ü, č…) lose their marks; everything else that is not a–z or 0–9 is a hyphen.
        var builder = new StringBuilder(transliterated.Length);
        foreach (var c in transliterated.ToString().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '-');
            }
        }

        var slug = Truncate(Hyphens().Replace(builder.ToString(), "-").Trim('-'), maxLength);
        return slug.Length > 0 ? slug : fallback;
    }

    /// <summary>
    /// The first of <c>slug</c>, <c>slug-2</c>, <c>slug-3</c>… not in <paramref name="taken"/>, at most
    /// <paramref name="maxLength"/> characters (the base is shortened to make room for the suffix).
    /// </summary>
    public static string MakeUnique(string slug, int maxLength, IReadOnlySet<string> taken)
    {
        if (!taken.Contains(slug))
        {
            return slug;
        }

        for (var n = 2; ; n++)
        {
            var suffix = string.Create(CultureInfo.InvariantCulture, $"-{n}");
            var candidate = Truncate(slug, maxLength - suffix.Length) + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static string Truncate(string slug, int maxLength)
        => slug.Length <= maxLength ? slug : slug[..maxLength].TrimEnd('-');

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    [GeneratedRegex("-{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Hyphens();
}
