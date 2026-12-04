using System.Globalization;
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
    public async Task SignIn_RefreshCookie_IsHostOnly_WithoutDomain()
    {
        // Panel, API and client sites share goodpages.eu; a Domain attribute would send the cookie to all of them.
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();

        using var response = await SignInAsync(client, user.Email, TestUsers.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var header = response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith(RefreshTokenCookie.Name, StringComparison.Ordinal));
        header.ShouldNotContain("domain=", Case.Insensitive);
        SetCookie(response).Domain.HasValue.ShouldBeFalse();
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
    public async Task Refresh_RotatesToken_AndReuseWithinGracePeriodKeepsSessions()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var first = await SignInForCookieAsync(client, user.Email);
        var otherSession = await SignInForCookieAsync(client, user.Email);

        using var refreshed = await RefreshAsync(client, first);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refreshed.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken.ShouldNotBeNullOrWhiteSpace();
        var second = SetCookie(refreshed).Value.Value!;
        second.ShouldNotBe(first);

        // Second tab presents the token that was just rotated: rejected, but nothing else is revoked.
        using var reused = await RefreshAsync(client, first);
        (await ErrorAsync(reused, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.RefreshTokenInvalid);

        using var successorStillWorks = await RefreshAsync(client, second);
        successorStillWorks.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var otherSessionStillWorks = await RefreshAsync(client, otherSession);
        otherSessionStillWorks.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_ReuseAfterGracePeriod_RevokesAllSessions()
    {
        // No grace period, so any reuse counts as theft (stands in for "later than 30 s").
        await using var strict = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Jwt:RefreshTokenReuseGracePeriod"] = "00:00:00" })));
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = strict.CreateHttpsClient();
        var first = await SignInForCookieAsync(client, user.Email);
        var otherSession = await SignInForCookieAsync(client, user.Email);

        using var refreshed = await RefreshAsync(client, first);
        var second = SetCookie(refreshed).Value.Value!;

        using var reused = await RefreshAsync(client, first);
        (await ErrorAsync(reused, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.RefreshTokenInvalid);

        using var successor = await RefreshAsync(client, second);
        successor.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var other = await RefreshAsync(client, otherSession);
        other.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_ConcurrentWithSameToken_OneWinsAndSessionsSurvive()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var token = await SignInForCookieAsync(client, user.Email);
        var otherSession = await SignInForCookieAsync(client, user.Email);

        // Two tabs refresh at the same moment; whether the second one meets the row version check or the
        // grace period, exactly one gets a new token and nothing else is revoked.
        var responses = await Task.WhenAll(RefreshAsync(client, token), RefreshAsync(client, token));
        try
        {
            responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Unauthorized]);
            var winner = SetCookie(responses.Single(r => r.StatusCode == HttpStatusCode.OK)).Value.Value!;

            using var winnerRefresh = await RefreshAsync(client, winner);
            winnerRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var otherRefresh = await RefreshAsync(client, otherSession);
            otherRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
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

        var me = await client.GetFromJsonAsync<MeDto>(new Uri("/api/account/me", UriKind.Relative), TestJson.Options, Ct);

        me.ShouldNotBeNull();
        (me.Id, me.Email, me.DisplayName, me.IsOperator, me.PreferredLanguage).ShouldBe((user.Id, user.Email, user.DisplayName, true, (string?)null));
        me.Workspaces.ShouldBeEmpty();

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
        (await client.GetFromJsonAsync<MeDto>(new Uri("/api/account/me", UriKind.Relative), TestJson.Options, Ct))!.PreferredLanguage.ShouldBe("en");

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

    [Fact]
    public async Task Refresh_HasItsOwnLimit_SeparateFromSignIn()
    {
        // The default limits (10 sign-ins, 60 refreshes per minute); the shared factory raises both for other tests.
        RateLimitPolicies.SignInDefaultLimit.ShouldBe(10);
        RateLimitPolicies.RefreshDefaultLimit.ShouldBe(60);
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:SignIn:PermitLimit"] = RateLimitPolicies.SignInDefaultLimit.ToString(CultureInfo.InvariantCulture),
                ["RateLimiting:Refresh:PermitLimit"] = RateLimitPolicies.RefreshDefaultLimit.ToString(CultureInfo.InvariantCulture)
            })));
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = limited.CreateHttpsClient();

        // Sign-in 1 of 10, then 11 refreshes (rotating the cookie): none is limited.
        var cookie = await SignInForCookieAsync(client, user.Email);
        for (var refresh = 0; refresh < 11; refresh++)
        {
            using var refreshed = await RefreshAsync(client, cookie);
            refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
            cookie = SetCookie(refreshed).Value.Value!;
        }

        // Sign-ins 2-10 are allowed; the 11th is rejected.
        for (var signIn = 2; signIn <= RateLimitPolicies.SignInDefaultLimit; signIn++)
        {
            using var allowed = await SignInAsync(client, user.Email, TestUsers.Password);
            allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var rejected = await SignInAsync(client, user.Email, TestUsers.Password);
        (await ErrorAsync(rejected, HttpStatusCode.TooManyRequests)).Code.ShouldBe(CommonErrors.TooManyRequests);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password)
        => client.PostAsJsonAsync(new Uri("/api/account/sign-in", UriKind.Relative), new { email, password }, Ct);

    private static async Task<string> SignInForCookieAsync(HttpClient client, string email)
    {
        using var response = await SignInAsync(client, email, TestUsers.Password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return SetCookie(response).Value.Value!;
    }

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
