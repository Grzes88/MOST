using System.Net;
using System.Net.Http.Json;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.IntegrationTests.Localization;

[Collection(ApiCollection.Name)]
public sealed class LocalizedErrorTests(MostApiFactory factory)
{
    private static readonly Guid MissingId = Guid.Parse("0193a0c4-0000-7000-8000-000000000001");

    [Theory]
    [InlineData("pl", "pl", "Nie znaleziono obiektu", "o identyfikatorze 0193a0c4-0000-7000-8000-000000000001.")]
    [InlineData("pl-PL,pl;q=0.9", "pl", "Nie znaleziono obiektu", "o identyfikatorze 0193a0c4-0000-7000-8000-000000000001.")]
    [InlineData("en", "en", "resource.", "with identifier 0193a0c4-0000-7000-8000-000000000001 was not found.")]
    [InlineData("de", "en", "resource.", "with identifier 0193a0c4-0000-7000-8000-000000000001 was not found.")]
    [InlineData(null, "pl", "Nie znaleziono obiektu", "o identyfikatorze 0193a0c4-0000-7000-8000-000000000001.")]
    public async Task NotFound_IsTranslatedToRequestedLanguage(
        string? acceptLanguage,
        string expectedLanguage,
        string expectedStart,
        string expectedEnd)
    {
        using var response = await GetAsync($"/api/test/items/{MissingId}", acceptLanguage);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentLanguage.ShouldBe([expectedLanguage]);

        var error = await ReadErrorAsync(response);
        error.Code.ShouldBe(CommonErrors.NotFound);
        error.Reason.ShouldStartWith(expectedStart);
        error.Reason.ShouldEndWith(expectedEnd);
    }

    [Theory]
    [InlineData("pl", "Dane są niepoprawne.", "Rozmiar strony musi mieścić się w zakresie 1–100.")]
    [InlineData("en", "The submitted data is invalid.", "The page size must be between 1 and 100.")]
    [InlineData("de-DE", "The submitted data is invalid.", "The page size must be between 1 and 100.")]
    [InlineData(null, "Dane są niepoprawne.", "Rozmiar strony musi mieścić się w zakresie 1–100.")]
    public async Task ValidationErrors_AreTranslatedWithPlaceholders(
        string? acceptLanguage,
        string expectedReason,
        string expectedPageSizeError)
    {
        using var response = await GetAsync("/api/test/items?page=1&pageSize=500", acceptLanguage);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var error = await ReadErrorAsync(response);
        error.Code.ShouldBe(CommonErrors.ValidationFailed);
        error.Reason.ShouldBe(expectedReason);
        error.Errors.ShouldNotBeNull();
        error.Errors["pageSize"].ShouldBe([expectedPageSizeError]);
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData(null, "pl")]
    public async Task SuccessfulResponse_HasContentLanguage(string? acceptLanguage, string expectedLanguage)
    {
        using var response = await GetAsync("/api/health", acceptLanguage);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentLanguage.ShouldBe([expectedLanguage]);
    }

    private async Task<HttpResponseMessage> GetAsync(string url, string? acceptLanguage)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Relative));
        if (acceptLanguage is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<ErrorResponse> ReadErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ErrorResponse>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull();
}
