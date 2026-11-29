using System.Diagnostics;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Most.Core.Exceptions;
using Npgsql;

namespace Most.Infrastructure.Exceptions;

internal sealed partial class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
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
            var (statusCode, code, reason, errors) = Map(exception);

            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                LogUnhandledException(logger, exception);
            }

            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse(code, reason, errors, traceId, statusCode),
                context.RequestAborted);
        }
    }

    private static (int StatusCode, string Code, string Reason, IReadOnlyDictionary<string, string[]>? Errors) Map(
        Exception exception)
        => exception switch
        {
            ValidationException validation => (
                StatusCodes.Status400BadRequest,
                "validation_failed",
                "Przesłane dane są nieprawidłowe.",
                validation.Errors
                    .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray())),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message, null),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Code, e.Message, null),
            UnauthorizedException e => (StatusCodes.Status401Unauthorized, e.Code, e.Message, null),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Message, null),
            CustomException e => (StatusCodes.Status400BadRequest, e.Code, e.Message, null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (
                StatusCodes.Status409Conflict,
                "duplicate",
                "Obiekt o podanych danych już istnieje.",
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                "server_error",
                "Wystąpił nieoczekiwany błąd. Spróbuj ponownie później.",
                null)
        };

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing the request.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);
}
