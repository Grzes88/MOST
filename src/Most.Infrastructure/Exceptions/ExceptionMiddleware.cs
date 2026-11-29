using System.Diagnostics;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Most.Core.Errors;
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
                CommonErrors.ValidationFailed,
                CommonErrors.ValidationFailed,
                validation.Errors
                    .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorCode).Distinct().ToArray())),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Code, null),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Code, e.Code, null),
            UnauthorizedException e => (StatusCodes.Status401Unauthorized, e.Code, e.Code, null),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Code, null),
            CustomException e => (StatusCodes.Status400BadRequest, e.Code, e.Code, null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (
                StatusCodes.Status409Conflict,
                CommonErrors.Duplicate,
                CommonErrors.Duplicate,
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                CommonErrors.Unexpected,
                CommonErrors.Unexpected,
                null)
        };

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing the request.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);
}
