using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Errors;
using Most.Infrastructure.DAL;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Features.Operator;

[Collection(ApiCollection.Name)]
public sealed class CreateUserTests(MostApiFactory factory)
{
    private static readonly Uri Users = new("/api/operator/users", UriKind.Relative);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BootstrapOperator_CanSignIn_AndCreateUserWhoCanSignIn()
    {
        using var client = factory.CreateHttpsClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await SignInAsync(client, MostApiFactory.BootstrapOperatorEmail, MostApiFactory.BootstrapOperatorPassword));
        var email = $"new-{Guid.NewGuid():N}@example.com";

        using var created = await client.PostAsJsonAsync(Users, new { email, displayName = "Nowa Osoba", password = "Temporary-Pass-1" }, Ct);

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<Guid>(Ct);
        id.ShouldNotBe(Guid.Empty);

        using var newUser = factory.CreateHttpsClient();
        newUser.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await SignInAsync(newUser, email, "Temporary-Pass-1"));
        var me = await newUser.GetFromJsonAsync<MeDto>(new Uri("/api/account/me", UriKind.Relative), TestJson.Options, Ct);
        me.ShouldNotBeNull();
        (me.Id, me.Email, me.DisplayName, me.IsOperator, me.PreferredLanguage).ShouldBe((id, email, "Nowa Osoba", false, (string?)null));
        me.Workspaces.ShouldBeEmpty();
    }

    [Fact]
    public async Task NonOperator_GetsOperatorOnly()
    {
        var user = await factory.CreateUserAsync();
        using var client = factory.CreateClientFor(user);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.PostAsJsonAsync(Users, new { email = "x@example.com", displayName = "X X", password = "Temporary-Pass-1" }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.Forbidden);
        error.Code.ShouldBe(IdentityErrors.OperatorOnly);
        error.Reason.ShouldBe("Ta operacja jest dostępna tylko dla operatora.");
    }

    [Fact]
    public async Task Anonymous_IsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Users, new { email = "x@example.com", displayName = "X X", password = "Temporary-Pass-1" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DuplicateEmail_IsConflict()
    {
        var existing = await factory.CreateUserAsync();
        using var client = await OperatorClientAsync();

        using var response = await client.PostAsJsonAsync(Users, new { email = existing.Email.ToUpperInvariant(), displayName = "Kopia", password = "Temporary-Pass-1" }, Ct);

        (await ErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(IdentityErrors.EmailTaken);
    }

    [Fact]
    public async Task RejectedPassword_LeavesNoUserBehind()
    {
        using var client = await OperatorClientAsync();
        var email = $"weak-{Guid.NewGuid():N}@example.com";

        using var response = await client.PostAsJsonAsync(Users, new { email, displayName = "Słabe Hasło", password = "short" }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(IdentityErrors.PasswordInvalid);
        error.Reason.ShouldContain("8");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        (await ((IAppDbContext)db).Users.AnyAsync(u => u.Email == email, Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task InvalidInput_ReturnsFieldErrors()
    {
        using var client = await OperatorClientAsync();

        using var response = await client.PostAsJsonAsync(Users, new { email = "not-an-email", displayName = "X", password = "" }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(CommonErrors.ValidationFailed);
        error.Errors.ShouldNotBeNull();
        error.Errors.Keys.ShouldBe(["email", "displayName", "password"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("", "Nazwa jest wymagana.")]
    [InlineData("X", "Nazwa musi mieć od 2 do 80 znaków.")]
    public async Task DisplayNameErrors_HaveOneCompleteMessage(string displayName, string expected)
    {
        using var client = await OperatorClientAsync();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.PostAsJsonAsync(
            Users,
            new { email = $"n-{Guid.NewGuid():N}@example.com", displayName, password = "Temporary-Pass-1" },
            Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Errors.ShouldNotBeNull();
        error.Errors["displayName"].ShouldBe([expected]);
    }

    [Fact]
    public async Task BootstrapOperator_IsCreatedOnce()
    {
        // A second host on the same database runs the bootstrap again; it must not add another operator.
        await using var second = factory.WithWebHostBuilder(_ => { });
        using var _ = second.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        (await ((IAppDbContext)db).Users.CountAsync(u => u.Email == MostApiFactory.BootstrapOperatorEmail, Ct)).ShouldBe(1);
    }

    private async Task<HttpClient> OperatorClientAsync()
        => factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

    private static async Task<string> SignInAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync(new Uri("/api/account/sign-in", UriKind.Relative), new { email, password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AccessTokenDto>(Ct))!.AccessToken;
    }

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
