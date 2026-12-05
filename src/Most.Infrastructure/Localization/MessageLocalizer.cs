using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Most.Application.Abstractions;
using Most.Core.Errors;

namespace Most.Infrastructure.Localization;

internal sealed partial class MessageLocalizer(ILogger<MessageLocalizer> logger) : IMessageLocalizer
{
    /// <summary>Messages.resx is Polish (neutral); Messages.&lt;language&gt;.resx are satellite translations.</summary>
    internal static readonly ResourceManager Resources = new(
        "Most.Infrastructure.Localization.Resources.Messages",
        typeof(MessageLocalizer).Assembly);

    public string Localize(string code, IReadOnlyDictionary<string, object?>? arguments = null)
    {
        // Missing in the current language → parent culture → neutral (Polish) resources.
        var template = Resources.GetString(code, CultureInfo.CurrentUICulture);

        if (template is null)
        {
            LogMissingTranslation(logger, code, CultureInfo.CurrentUICulture.Name);
            return code;
        }

        if (arguments is null || arguments.Count == 0)
        {
            return template;
        }

        return PlaceholderPattern().Replace(template, match =>
            arguments.TryGetValue(match.Groups["name"].Value, out var value)
                ? FormatArgument(value)
                : match.Value);
    }

    private string FormatArgument(object? value)
        => value switch
        {
            null => string.Empty,
            MessageCode messageCode => Localize(messageCode.Code),
            IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture),
            _ => value.ToString() ?? string.Empty
        };

    [GeneratedRegex(@"\{(?<name>[A-Za-z][A-Za-z0-9_]*)\}")]
    private static partial Regex PlaceholderPattern();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Missing translation for message code {Code} (culture {Culture}).")]
    private static partial void LogMissingTranslation(ILogger logger, string code, string culture);
}
