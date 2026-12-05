using System.Diagnostics.CodeAnalysis;

namespace Most.Core.Common;

public static class StringExtensions
{
    public static bool IsSet([NotNullWhen(true)] this string? value) => !string.IsNullOrWhiteSpace(value);

    public static bool IsNotSet([NotNullWhen(false)] this string? value) => string.IsNullOrWhiteSpace(value);
}
