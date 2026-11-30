using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Net.Http.Headers;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Errors;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Features.Identity;

[Collection(ApiCollection.Name)]
public sealed class AccountTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SignIn_ReturnsAccessToken_AndRefreshTokenOnlyInStrictCookie()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();

        using var response = await SignInAsync(client, user.Email, TestUsers.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldContain("accessToken");
        body.ShouldNotContain("refresh", Case.Insensitive);

        var cookie = SetCookie(response);
        cookie.Name.Value.ShouldBe(RefreshTokenCookie.Name);
        cookie.HttpOnly.ShouldBeTrue();
        cookie.Secure.ShouldBeTrue();
        cookie.SameSite.ShouldBe(SameSiteMode.Strict);
        cookie.Path.Value.ShouldBe(RefreshTokenCookie.Path);
        cookie.Expires.ShouldNotBeNull();
    }

    [Fact]
    public async Task SignIn_WrongPasswordAndUnknownEmail_GiveSameError()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();

        using var wrongPassword = await SignInAsync(client, user.Email, "Wrong-Password-1");
        using var unknownEmail = await SignInAsync(client, "nobody@example.com", TestUsers.Password);

        var first = await ErrorAsync(wrongPassword, HttpStatusCode.Unauthorized);
        var second = await ErrorAsync(unknownEmail, HttpStatusCode.Unauthorized);
        first.Code.ShouldBe(IdentityErrors.InvalidCredentials);
        second.Code.ShouldBe(IdentityErrors.InvalidCredentials);
        second.Reason.ShouldBe(first.Reason);
    }

    [Fact]
    public async Task SignIn_AfterFiveFailures_IsLockedOut_WithSameError()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();

        for (var attempt = 0; attempt < AuthExtensions.MaxFailedSignInAttempts; attempt++)
        {
            using var failed = await SignInAsync(client, user.Email, "Wrong-Password-1");
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var correctButLocked = await SignInAsync(client, user.Email, TestUsers.Password);

        (await ErrorAsync(correctButLocked, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.InvalidCredentials);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReuseRevokesAllSessions()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        using var signIn = await SignInAsync(client, user.Email, TestUsers.Password);
        var first = SetCookie(signIn).Value.Value!;

        using var refreshed = await RefreshAsync(client, first);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refreshed.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken.ShouldNotBeNullOrWhiteSpace();
        var second = SetCookie(refreshed).Value.Value!;
        second.ShouldNotBe(first);

        // The old token was rotated away; using it again means it leaked.
        using var reused = await RefreshAsync(client, first);
        (await ErrorAsync(reused, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.RefreshTokenInvalid);

        // ...so the newest token is revoked as well.
        using var afterReuse = await RefreshAsync(client, second);
        afterReuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_IsUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        using var response = await client.PostAsync(new Uri("/api/account/refresh", UriKind.Relative), null, Ct);

        (await ErrorAsync(response, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.RefreshTokenInvalid);
    }

    [Fact]
    public async Task SignOut_RevokesRefreshToken_AndDeletesCookie()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        using var signIn = await SignInAsync(client, user.Email, TestUsers.Password);
        var accessToken = (await signIn.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken;
        var refreshToken = SetCookie(signIn).Value.Value!;

        using var signOut = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/account/sign-out", UriKind.Relative));
        signOut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        signOut.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        using var signedOut = await client.SendAsync(signOut, Ct);

        signedOut.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        SetCookie(signedOut).Expires!.Value.ShouldBeLessThan(DateTimeOffset.UtcNow);
        using var refresh = await RefreshAsync(client, refreshToken);
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_ReturnsProfile_AndRequiresSignIn()
    {
        var user = await factory.CreateUserAsync(isOperator: true);
        using var client = factory.CreateClientFor(user);

        var me = await client.GetFromJsonAsync<MeDto>(new Uri("/api/account/me", UriKind.Relative), Ct);

        me.ShouldBe(new MeDto(user.Id, user.Email, user.DisplayName, IsOperator: true, PreferredLanguage: null));

        using var anonymous = factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync(new Uri("/api/account/me", UriKind.Relative), Ct);
        unauthorized.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Preferences_ChangeLanguage_AndRejectUnsupported()
    {
        var user = await factory.CreateUserAsync();
        using var client = factory.CreateClientFor(user);

        using var saved = await client.PutAsJsonAsync(new Uri("/api/account/preferences", UriKind.Relative), new { preferredLanguage = "en" }, Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<MeDto>(new Uri("/api/account/me", UriKind.Relative), Ct))!.PreferredLanguage.ShouldBe("en");

        using var rejected = await client.PutAsJsonAsync(new Uri("/api/account/preferences", UriKind.Relative), new { preferredLanguage = "de" }, Ct);
        var error = await ErrorAsync(rejected, HttpStatusCode.BadRequest);
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("preferredLanguage");
    }

    [Fact]
    public async Task SignIn_IsRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:SignIn:PermitLimit"] = "2" })));
        using var client = limited.CreateHttpsClient();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await SignInAsync(client, "nobody@example.com", "Wrong-Password-1");
            allowed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var rejected = await SignInAsync(client, "nobody@example.com", "Wrong-Password-1");

        (await ErrorAsync(rejected, HttpStatusCode.TooManyRequests)).Code.ShouldBe(CommonErrors.TooManyRequests);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password)
        => client.PostAsJsonAsync(new Uri("/api/account/sign-in", UriKind.Relative), new { email, password }, Ct);

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/account/refresh", UriKind.Relative));
        request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        return client.SendAsync(request, Ct);
    }

    private static SetCookieHeaderValue SetCookie(HttpResponseMessage response)
        => SetCookieHeaderValue.Parse(response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith(RefreshTokenCookie.Name, StringComparison.Ordinal)));

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
