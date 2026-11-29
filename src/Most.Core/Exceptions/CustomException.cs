using System.Collections.ObjectModel;
using System.Globalization;

namespace Most.Core.Exceptions;

/// <summary>
/// Base class for all exceptions that are translated into a client-facing error response.
/// Holds a message code and its arguments, never a ready-made text: translation happens at the edge.
/// </summary>
public abstract class CustomException : Exception
{
    private static readonly IReadOnlyDictionary<string, object?> NoArguments =
        ReadOnlyDictionary<string, object?>.Empty;

    protected CustomException(string code, object? arguments = null, Exception? innerException = null)
        : this(code, ToDictionary(arguments), innerException)
    {
    }

    private CustomException(string code, IReadOnlyDictionary<string, object?> arguments, Exception? innerException)
        : base(FormatLogMessage(code, arguments), innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        Code = code;
        Arguments = arguments;
    }

    /// <summary>Message code, e.g. <c>common.not_found</c>.</summary>
    public string Code { get; }

    /// <summary>Values for the placeholders in the translated message, e.g. <c>Max</c> → 80.</summary>
    public IReadOnlyDictionary<string, object?> Arguments { get; }

    private static IReadOnlyDictionary<string, object?> ToDictionary(object? arguments)
        => arguments switch
        {
            null => NoArguments,
            IReadOnlyDictionary<string, object?> dictionary => dictionary,
            _ => arguments
                .GetType()
                .GetProperties()
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .ToDictionary(p => p.Name, p => p.GetValue(arguments))
        };

    // Log-friendly and language-independent: the code followed by its arguments.
    private static string FormatLogMessage(string code, IReadOnlyDictionary<string, object?> arguments)
        => arguments.Count == 0
            ? code
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{code} ({string.Join(", ", arguments.Select(a => $"{a.Key}={a.Value}"))})");
}
