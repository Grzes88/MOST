using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Most.Core.Exceptions;
using Most.Infrastructure.Exceptions;
using Npgsql;

namespace Most.UnitTests.Infrastructure;

public sealed class ExceptionMiddlewareTests
{
    public static TheoryData<Exception, int, string> CustomExceptions => new()
    {
        { new DomainException("Liczba porcji musi być większa niż 0."), 400, "domain_error" },
        { new NotFoundException<ExceptionMiddlewareTests>(42), 404, "not_found" },
        { new ForbiddenException(), 403, "forbidden" },
        { new UnauthorizedException(), 401, "unauthorized" },
        { new ConflictException("Obiekt już istnieje."), 409, "conflict" },
    };

    [Theory]
    [MemberData(nameof(CustomExceptions))]
    public async Task CustomException_IsMappedToStatusAndCode(Exception exception, int statusCode, string code)
    {
        var (context, body) = await InvokeAsync(exception);

        context.Response.StatusCode.ShouldBe(statusCode);
        body.Code.ShouldBe(code);
        body.Reason.ShouldBe(exception.Message);
        body.StatusCode.ShouldBe(statusCode);
        body.TraceId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ValidationException_Returns400WithErrorsPerField()
    {
        var exception = new ValidationException(
        [
            new ValidationFailure("Title", "Tytuł jest wymagany."),
            new ValidationFailure("Title", "Tytuł musi mieć od 3 do 80 znaków."),
            new ValidationFailure("Servings", "Liczba porcji musi być większa niż 0.")
        ]);

        var (context, body) = await InvokeAsync(exception);

        context.Response.StatusCode.ShouldBe(400);
        body.Code.ShouldBe("validation_failed");
        body.Errors.ShouldNotBeNull();
        body.Errors["title"].Length.ShouldBe(2);
        body.Errors["servings"].ShouldBe(["Liczba porcji musi być większa niż 0."]);
    }

    [Fact]
    public async Task UniqueViolation_Returns409Duplicate()
    {
        var postgres = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);

        var (context, body) = await InvokeAsync(new DbUpdateException("Save failed.", postgres));

        context.Response.StatusCode.ShouldBe(409);
        body.Code.ShouldBe("duplicate");
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutInternalDetails()
    {
        var (context, body) = await InvokeAsync(new InvalidOperationException("secret internals"));

        context.Response.StatusCode.ShouldBe(500);
        body.Code.ShouldBe("server_error");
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
