namespace Most.Application.Abstractions;

/// <summary>
/// Translates message codes (see <c>Most.Core.Errors</c>) into the current user's language.
/// </summary>
public interface IMessageLocalizer
{
    /// <summary>
    /// Returns the text for <paramref name="code"/> in the current UI culture with <c>{Placeholder}</c>
    /// values taken from <paramref name="arguments"/>. Returns the code itself when no translation exists.
    /// </summary>
    string Localize(string code, IReadOnlyDictionary<string, object?>? arguments = null);
}
