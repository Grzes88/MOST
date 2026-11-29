using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Most.Application.Abstractions;
using Most.Core.Errors;
using Most.Core.Exceptions;
using Npgsql;

namespace Most.Infrastructure.Exceptions;

/// <summary>
/// Turns exceptions into the error response and is the only place where message codes are translated
/// into the user's language (set earlier by request localization).
/// </summary>
internal sealed partial class ExceptionMiddleware(
    RequestDelegate next,
    IMessageLocalizer localizer,
    ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected, so there is no one to send a response to.
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var error = Map(exception);

            if (error.StatusCode >= StatusCodes.Status500InternalServerError)
            {
                LogUnhandledException(logger, exception);
            }

            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            // Clear() also drops headers, so the language header is set again.
            context.Response.Clear();
            context.Response.Headers.ContentLanguage = CultureInfo.CurrentUICulture.Name;
            context.Response.StatusCode = error.StatusCode;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse(
                    error.Code,
                    localizer.Localize(error.Code, error.Arguments),
                    error.Errors,
                    traceId,
                    error.StatusCode),
                context.RequestAborted);
        }
    }

    private MappedError Map(Exception exception)
        => exception switch
        {
            ValidationException validation => new MappedError(
                StatusCodes.Status400BadRequest,
                CommonErrors.ValidationFailed,
                Errors: validation.Errors
                    .GroupBy(f => JsonNamingPolicy.CamelCase.ConvertName(f.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(Localize).Distinct().ToArray())),
            NotFoundException e => new MappedError(StatusCodes.Status404NotFound, e.Code, e.Arguments),
            ForbiddenException e => new MappedError(StatusCodes.Status403Forbidden, e.Code, e.Arguments),
            UnauthorizedException e => new MappedError(StatusCodes.Status401Unauthorized, e.Code, e.Arguments),
            ConflictException e => new MappedError(StatusCodes.Status409Conflict, e.Code, e.Arguments),
            CustomException e => new MappedError(StatusCodes.Status400BadRequest, e.Code, e.Arguments),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                new MappedError(StatusCodes.Status409Conflict, CommonErrors.Duplicate),
            _ => new MappedError(StatusCodes.Status500InternalServerError, CommonErrors.Unexpected)
        };

    // FluentValidation placeholders such as {MaxLength} or {ComparisonValue} are passed to the translation.
    private string Localize(ValidationFailure failure)
        => localizer.Localize(
            failure.ErrorCode,
            failure.FormattedMessagePlaceholderValues?.ToDictionary(p => p.Key, p => (object?)p.Value));

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing the request.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);

    private sealed record MappedError(
        int StatusCode,
        string Code,
        IReadOnlyDictionary<string, object?>? Arguments = null,
        IReadOnlyDictionary<string, string[]>? Errors = null);
}
