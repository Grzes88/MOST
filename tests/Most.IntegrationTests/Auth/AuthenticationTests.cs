using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public sealed class AuthenticationTests(MostApiFactory factory)
{
    [Theory]
    [InlineData("pl", "Musisz się zalogować.")]
    [InlineData("en", "You must sign in.")]
    public async Task EndpointWithoutAttribute_RequiresSignIn_WithLocalizedError(string language, string expectedReason)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/test/items/protected", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd(language);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ShouldContain(new AuthenticationHeaderValue("Bearer"));
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(TestContext.Current.CancellationToken);
        error.ShouldNotBeNull();
        error.Code.ShouldBe(CommonErrors.Unauthorized);
        error.Reason.ShouldBe(expectedReason);
    }

    [Fact]
    public async Task InvalidToken_IsRejected()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        using var response = await client.GetAsync(
            new Uri("/api/test/items/protected", UriKind.Relative),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AnonymousEndpoint_StaysOpen()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
