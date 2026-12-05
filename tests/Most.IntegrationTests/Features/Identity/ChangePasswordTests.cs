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
public sealed class ChangePasswordTests(MostApiFactory factory)
{
    private const string NewPassword = "New-Password-2";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ChangePassword_ChangesPassword_KeepsThisSession_AndEndsOtherSessions()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var current = await SignInAsync(client, user.Email, TestUsers.Password);
        var other = await SignInAsync(client, user.Email, TestUsers.Password);

        using var changed = await ChangePasswordAsync(client, current, TestUsers.Password, NewPassword);

        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await changed.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken.ShouldNotBeNullOrWhiteSpace();
        var rotated = SetCookie(changed);
        rotated.Value.Value.ShouldNotBe(current.RefreshToken);
        rotated.SameSite.ShouldBe(SameSiteMode.Strict);
        rotated.Domain.HasValue.ShouldBeFalse();

        // Only the new password signs in.
        using var oldPassword = await PostSignInAsync(client, user.Email, TestUsers.Password);
        (await ErrorAsync(oldPassword, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.InvalidCredentials);
        using var newPassword = await PostSignInAsync(client, user.Email, NewPassword);
        newPassword.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The other session is over; this one goes on with the rotated cookie.
        using var otherRefresh = await RefreshAsync(client, other.RefreshToken!);
        (await ErrorAsync(otherRefresh, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.RefreshTokenInvalid);
        using var thisRefresh = await RefreshAsync(client, rotated.Value.Value!);
        thisRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_PreviousCookieOfThisSession_IsRejected_WithoutEndingTheNewOne()
    {
        // A second tab refreshing with the cookie from before the change (rotation, grace period).
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var current = await SignInAsync(client, user.Email, TestUsers.Password);

        using var changed = await ChangePasswordAsync(client, current, TestUsers.Password, NewPassword);
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = SetCookie(changed).Value.Value!;

        using var previous = await RefreshAsync(client, current.RefreshToken!);
        previous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var successor = await RefreshAsync(client, rotated);
        successor.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_WithoutRefreshCookie_EndsAllSessions_AndStartsANewOne()
    {
        // E.g. PowerShell with an access token only (docs/deploy.md).
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        using var changed = await ChangePasswordAsync(client, session with { RefreshToken = null }, TestUsers.Password, NewPassword);

        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var oldSession = await RefreshAsync(client, session.RefreshToken!);
        oldSession.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var newSession = await RefreshAsync(client, SetCookie(changed).Value.Value!);
        newSession.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_IsRejected_AndChangesNothing()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        using var rejected = await ChangePasswordAsync(client, session, "Wrong-Password-1", NewPassword);

        (await ErrorAsync(rejected, HttpStatusCode.BadRequest)).Code.ShouldBe(IdentityErrors.CurrentPasswordInvalid);
        using var oldPassword = await PostSignInAsync(client, user.Email, TestUsers.Password);
        oldPassword.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var refresh = await RefreshAsync(client, session.RefreshToken!);
        refresh.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_NewPasswordAgainstPolicy_IsRejectedWithRequiredLength()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        using var tooWeak = await ChangePasswordAsync(client, session, TestUsers.Password, "weak");

        var error = await ErrorAsync(tooWeak, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(IdentityErrors.PasswordInvalid);
        error.Reason.ShouldContain(AuthExtensions.PasswordMinLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var oldPassword = await PostSignInAsync(client, user.Email, TestUsers.Password);
        oldPassword.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_ValidatesInput()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        using var same = await ChangePasswordAsync(client, session, TestUsers.Password, TestUsers.Password);
        var sameError = await ErrorAsync(same, HttpStatusCode.BadRequest);
        sameError.Errors.ShouldNotBeNull();
        sameError.Errors.ShouldContainKey("newPassword");

        using var empty = await ChangePasswordAsync(client, session, "", "");
        var emptyError = await ErrorAsync(empty, HttpStatusCode.BadRequest);
        emptyError.Errors.ShouldNotBeNull();
        emptyError.Errors.ShouldContainKey("currentPassword");
        emptyError.Errors.ShouldContainKey("newPassword");
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_CountsTowardsLockout_AndLockedAccountIsRejected()
    {
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = factory.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        for (var attempt = 0; attempt < AuthExtensions.MaxFailedSignInAttempts; attempt++)
        {
            using var failed = await ChangePasswordAsync(client, session, "Wrong-Password-1", NewPassword);
            failed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // Locked: the right current password does not help, here or at sign-in.
        using var correctButLocked = await ChangePasswordAsync(client, session, TestUsers.Password, NewPassword);
        (await ErrorAsync(correctButLocked, HttpStatusCode.BadRequest)).Code.ShouldBe(IdentityErrors.CurrentPasswordInvalid);
        using var signIn = await PostSignInAsync(client, user.Email, TestUsers.Password);
        (await ErrorAsync(signIn, HttpStatusCode.Unauthorized)).Code.ShouldBe(IdentityErrors.InvalidCredentials);
    }

    [Fact]
    public async Task ChangePassword_RequiresSignIn()
    {
        using var client = factory.CreateHttpsClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/api/account/password", UriKind.Relative),
            new { currentPassword = TestUsers.Password, newPassword = NewPassword },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangePassword_IsRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:ChangePassword:PermitLimit"] = "2" })));
        RateLimitPolicies.ChangePasswordDefaultLimit.ShouldBe(RateLimitPolicies.SignInDefaultLimit);
        var user = await factory.CreateUserAsync(password: TestUsers.Password);
        using var client = limited.CreateHttpsClient();
        var session = await SignInAsync(client, user.Email, TestUsers.Password);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await ChangePasswordAsync(client, session, "", NewPassword);
            allowed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using var rejected = await ChangePasswordAsync(client, session, TestUsers.Password, NewPassword);

        (await ErrorAsync(rejected, HttpStatusCode.TooManyRequests)).Code.ShouldBe(CommonErrors.TooManyRequests);
    }

    private sealed record Session(string AccessToken, string? RefreshToken);

    private static Task<HttpResponseMessage> PostSignInAsync(HttpClient client, string email, string password)
        => client.PostAsJsonAsync(new Uri("/api/account/sign-in", UriKind.Relative), new { email, password }, Ct);

    private static async Task<Session> SignInAsync(HttpClient client, string email, string password)
    {
        using var response = await PostSignInAsync(client, email, password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var accessToken = (await response.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken;
        return new Session(accessToken, SetCookie(response).Value.Value!);
    }

    private static Task<HttpResponseMessage> ChangePasswordAsync(
        HttpClient client,
        Session session,
        string currentPassword,
        string newPassword)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/account/password", UriKind.Relative))
        {
            Content = JsonContent.Create(new { currentPassword, newPassword })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        if (session.RefreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={session.RefreshToken}");
        }

        return client.SendAsync(request, Ct);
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
