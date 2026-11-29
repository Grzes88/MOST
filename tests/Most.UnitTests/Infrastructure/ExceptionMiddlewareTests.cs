using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Most.Core.Errors;
using Most.Core.Exceptions;
using Most.Infrastructure.Exceptions;
using Npgsql;

namespace Most.UnitTests.Infrastructure;

public sealed class ExceptionMiddlewareTests
{
    public static TheoryData<Exception, int, string> CustomExceptions => new()
    {
        { new DomainException(CommonErrors.PageInvalid), 400, CommonErrors.PageInvalid },
        { new NotFoundException<ExceptionMiddlewareTests>(42), 404, CommonErrors.NotFound },
        { new ForbiddenException(), 403, CommonErrors.Forbidden },
        { new UnauthorizedException(), 401, CommonErrors.Unauthorized },
        { new ConflictException(), 409, CommonErrors.Conflict },
    };

    [Theory]
    [MemberData(nameof(CustomExceptions))]
    public async Task CustomException_IsMappedToStatusAndCode(Exception exception, int statusCode, string code)
    {
        var (context, body) = await InvokeAsync(exception);

        context.Response.StatusCode.ShouldBe(statusCode);
        body.Code.ShouldBe(code);
        body.Reason.ShouldBe(code);
        body.StatusCode.ShouldBe(statusCode);
        body.TraceId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ValidationException_Returns400WithErrorsPerField()
    {
        var exception = new ValidationException(
        [
            new ValidationFailure("Title", string.Empty) { ErrorCode = CommonErrors.PageInvalid },
            new ValidationFailure("Title", string.Empty) { ErrorCode = CommonErrors.PageSizeInvalid },
            new ValidationFailure("Servings", string.Empty) { ErrorCode = CommonErrors.PageInvalid }
        ]);

        var (context, body) = await InvokeAsync(exception);

        context.Response.StatusCode.ShouldBe(400);
        body.Code.ShouldBe(CommonErrors.ValidationFailed);
        body.Errors.ShouldNotBeNull();
        body.Errors["title"].Length.ShouldBe(2);
        body.Errors["servings"].ShouldBe([CommonErrors.PageInvalid]);
    }

    [Fact]
    public async Task UniqueViolation_Returns409Duplicate()
    {
        var postgres = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);

        var (context, body) = await InvokeAsync(new DbUpdateException("Save failed.", postgres));

        context.Response.StatusCode.ShouldBe(409);
        body.Code.ShouldBe(CommonErrors.Duplicate);
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutInternalDetails()
    {
        var (context, body) = await InvokeAsync(new InvalidOperationException("secret internals"));

        context.Response.StatusCode.ShouldBe(500);
        body.Code.ShouldBe(CommonErrors.Unexpected);
        body.Reason.ShouldNotContain("secret");
    }

    private static async Task<(HttpContext Context, ErrorResponse Body)> InvokeAsync(Exception exception)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionMiddleware(_ => throw exception, NullLogger<ExceptionMiddleware>.Instance);
        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<ErrorResponse>(
            context.Response.Body,
            JsonSerializerOptions.Web,
            TestContext.Current.CancellationToken);

        return (context, body.ShouldNotBeNull());
    }
}
