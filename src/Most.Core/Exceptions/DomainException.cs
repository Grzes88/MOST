using System.Collections.ObjectModel;

namespace Most.Core.Exceptions;

public sealed class DomainException : CustomException
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> NoFieldErrors =
        ReadOnlyDictionary<string, IReadOnlyList<string>>.Empty;

    public DomainException(string code, object? arguments = null)
        : base(code, arguments)
    {
        FieldErrors = NoFieldErrors;
    }

    /// <param name="code">The overall message code.</param>
    /// <param name="fieldErrors">Message codes per field (camelCase path, e.g. <c>recipe.servings</c>).</param>
    public DomainException(string code, IReadOnlyDictionary<string, IReadOnlyList<string>> fieldErrors)
        : base(code)
    {
        FieldErrors = fieldErrors;
    }

    /// <summary>
    /// Message codes per field, for rules that are checked together (e.g. completeness before publication).
    /// Translated by the exception middleware into the <c>errors</c> of the response.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FieldErrors { get; }
}
