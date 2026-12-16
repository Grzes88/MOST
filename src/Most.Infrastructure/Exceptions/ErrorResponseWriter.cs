using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Most.Application.Abstractions;
using Most.Infrastructure.Localization;

namespace Most.Infrastructure.Exceptions;

/// <summary>
/// Writes the error response format from docs/backend.md with the reason translated into the user's language.
/// Shared by the exception middleware, the execution context, authorization results and the rate limiter.
/// </summary>
internal sealed class ErrorResponseWriter(IMessageLocalizer localizer, RequestCultureResolver cultures)
{
    public async Task WriteAsync(
        HttpContext context,
        int statusCode,
        string code,
        IReadOnlyDictionary<string, object?>? arguments = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        RequestCultureResolver.Apply(await cultures.ResolveAsync(context));

        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        context.Response.StatusCode = statusCode;
        context.Response.Headers.ContentLanguage = CultureInfo.CurrentUICulture.Name;

        await context.Response.WriteAsJsonAsync(
            new ErrorResponse(code, localizer.Localize(code, arguments), errors, traceId, statusCode),
            context.RequestAborted);
    }
}
