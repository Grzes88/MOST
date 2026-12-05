using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Infrastructure.DAL;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Localization;

[Collection(ApiCollection.Name)]
public sealed class ProfileLanguageTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ProfileLanguage_WinsOverAcceptLanguage()
    {
        var user = await factory.CreateUserAsync();
        await SetPreferredLanguageAsync(user, "en");
        using var client = factory.CreateClientFor(user);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/test/items/{Guid.CreateVersion7()}", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("pl");
        using var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentLanguage.ShouldBe(["en"]);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct))!.Reason.ShouldEndWith("was not found.");
    }

    [Fact]
    public async Task WithoutProfileLanguage_AcceptLanguageApplies()
    {
        var user = await factory.CreateUserAsync();
        using var client = factory.CreateClientFor(user);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/test/items/{Guid.CreateVersion7()}", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("en");
        using var response = await client.SendAsync(request, Ct);

        response.Content.Headers.ContentLanguage.ShouldBe(["en"]);
    }

    [Theory]
    [InlineData("en", "You must sign in.")]
    [InlineData("pl", "Musisz się zalogować.")]
    public async Task ErrorBeforeLocalizationMiddleware_IsStillTranslated(string language, string expected)
    {
        // A token for a user that does not exist fails in the execution context, before request localization runs.
        var ghost = User.Create("ghost@example.com", "Ghost", false, DateTimeOffset.UtcNow);
        using var client = factory.CreateClientFor(ghost);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/account/me", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd(language);
        using var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentLanguage.ShouldBe([language]);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct);
        error!.Code.ShouldBe(CommonErrors.Unauthorized);
        error.Reason.ShouldBe(expected);
    }

    private async Task SetPreferredLanguageAsync(User user, string language)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        var tracked = await db.FindAsync<User>([user.Id], Ct);
        tracked!.ChangePreferredLanguage(language);
        await db.SaveChangesAsync(Ct);
        scope.ServiceProvider.GetRequiredService<IUserContextCache>().Invalidate(user.Id);
    }
}
