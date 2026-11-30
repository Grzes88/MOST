using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Exceptions;

/// <summary>
/// Writes the error response format from CLAUDE.md with the reason translated into the current UI culture.
/// Shared by the exception middleware, authorization results and the rate limiter.
/// </summary>
internal sealed class ErrorResponseWriter(IMessageLocalizer localizer)
{
    public Task WriteAsync(
        HttpContext context,
        int statusCode,
        string code,
        IReadOnlyDictionary<string, object?>? arguments = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        context.Response.StatusCode = statusCode;
        context.Response.Headers.ContentLanguage = CultureInfo.CurrentUICulture.Name;

        return context.Response.WriteAsJsonAsync(
            new ErrorResponse(code, localizer.Localize(code, arguments), errors, traceId, statusCode),
            context.RequestAborted);
    }
}
