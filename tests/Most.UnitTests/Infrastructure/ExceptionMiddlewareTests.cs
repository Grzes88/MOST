using System.Globalization;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Most.Core.Errors;
using Most.Core.Exceptions;
using Most.Infrastructure.Exceptions;
using Most.Infrastructure.Localization;
using Npgsql;

namespace Most.UnitTests.Infrastructure;

public sealed class ExceptionMiddlewareTests
{
    public static TheoryData<Exception, int, string> CustomExceptions => new()
    {
        { new DomainException(CommonErrors.PageInvalid, new { ComparisonValue = 0 }), 400, CommonErrors.PageInvalid },
        { new NotFoundException(CommonErrors.Duplicate, 42), 404, CommonErrors.NotFound },
        { new ForbiddenException(), 403, CommonErrors.Forbidden },
        { new UnauthorizedException(), 401, CommonErrors.Unauthorized },
        { new ConflictException(), 409, CommonErrors.Conflict },
    };

    [Theory]
    [MemberData(nameof(CustomExceptions))]
    public async Task CustomException_IsMappedToStatusAndCode(Exception exception, int statusCode, string code)
    {
        var (context, body) = await InvokeAsync(exception, "en");

        context.Response.StatusCode.ShouldBe(statusCode);
        body.Code.ShouldBe(code);
        body.Reason.ShouldNotBe(code);
        body.StatusCode.ShouldBe(statusCode);
        body.TraceId.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("pl", "Numer strony musi być większy niż 0.")]
    [InlineData("en", "The page number must be greater than 0.")]
    public async Task DomainException_ReasonIsTranslatedWithArguments(string culture, string expected)
    {
        var (context, body) = await InvokeAsync(
            new DomainException(CommonErrors.PageInvalid, new { ComparisonValue = 0 }),
            culture);

        body.Reason.ShouldBe(expected);
        context.Response.Headers.ContentLanguage.ToString().ShouldBe(culture);
    }

    [Fact]
    public async Task ValidationException_TranslatesEachFieldWithPlaceholders()
    {
        var exception = new ValidationException(
        [
            Failure("PageSize", CommonErrors.PageSizeInvalid, ("From", 1), ("To", 100)),
            Failure("Page", CommonErrors.PageInvalid, ("ComparisonValue", 0)),
        ]);

        var (context, body) = await InvokeAsync(exception, "pl");

        context.Response.StatusCode.ShouldBe(400);
        body.Code.ShouldBe(CommonErrors.ValidationFailed);
        body.Reason.ShouldBe("Dane są niepoprawne.");
        body.Errors.ShouldNotBeNull();
        body.Errors["pageSize"].ShouldBe(["Rozmiar strony musi mieścić się w zakresie 1–100."]);
        body.Errors["page"].ShouldBe(["Numer strony musi być większy niż 0."]);
    }

    [Fact]
    public async Task UniqueViolation_Returns409Duplicate()
    {
        var postgres = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);

        var (context, body) = await InvokeAsync(new DbUpdateException("Save failed.", postgres), "en");

        context.Response.StatusCode.ShouldBe(409);
        body.Code.ShouldBe(CommonErrors.Duplicate);
        body.Reason.ShouldBe("An item with the same data already exists.");
    }

    [Fact]
    public async Task BodyOverTheSizeLimit_Returns413RequestTooLarge()
    {
        var (context, body) = await InvokeAsync(new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge), "pl");

        context.Response.StatusCode.ShouldBe(StatusCodes.Status413PayloadTooLarge);
        body.Code.ShouldBe(CommonErrors.RequestTooLarge);
        body.Reason.ShouldBe("Przesłane dane są za duże.");
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutInternalDetails()
    {
        var (context, body) = await InvokeAsync(new InvalidOperationException("secret internals"), "en");

        context.Response.StatusCode.ShouldBe(500);
        body.Code.ShouldBe(CommonErrors.Unexpected);
        body.Reason.ShouldNotContain("secret");
    }

    private static ValidationFailure Failure(string property, string code, params (string Name, object Value)[] placeholders)
        => new(property, string.Empty)
        {
            ErrorCode = code,
            FormattedMessagePlaceholderValues = placeholders.ToDictionary(p => p.Name, p => p.Value)
        };

    /// <summary>The middleware picks the language itself (here from Accept-Language), as it runs first in the pipeline.</summary>
    private static async Task<(HttpContext Context, ErrorResponse Body)> InvokeAsync(Exception exception, string culture)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var context = new DefaultHttpContext();
            context.Request.Headers.AcceptLanguage = culture;
            context.Response.Body = new MemoryStream();

            var languages = new LanguageOptions { SupportedCultures = ["pl", "en"], DefaultCulture = "pl", FallbackCulture = "en" };
            var cultures = new RequestCultureResolver(Options.Create(new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture("pl"),
                SupportedCultures = [CultureInfo.GetCultureInfo("pl"), CultureInfo.GetCultureInfo("en")],
                SupportedUICultures = [CultureInfo.GetCultureInfo("pl"), CultureInfo.GetCultureInfo("en")],
                RequestCultureProviders = [new AcceptLanguageCultureProvider(languages)]
            }));

            var localizer = new MessageLocalizer(NullLogger<MessageLocalizer>.Instance);
            var middleware = new ExceptionMiddleware(
                _ => throw exception,
                localizer,
                new ErrorResponseWriter(localizer, cultures),
                cultures,
                NullLogger<ExceptionMiddleware>.Instance);
            await middleware.InvokeAsync(context);

            context.Response.Body.Position = 0;
            var body = await JsonSerializer.DeserializeAsync<ErrorResponse>(
                context.Response.Body,
                JsonSerializerOptions.Web,
                TestContext.Current.CancellationToken);

            return (context, body.ShouldNotBeNull());
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
