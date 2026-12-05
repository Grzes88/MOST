using System.Net.Http.Headers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Infrastructure.Auth;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Auth;

/// <summary>Creates users directly in the database and signs requests with tokens for them.</summary>
internal static class TestUsers
{
    public const string Password = "Test-Password-1";

    public static async Task<User> CreateUserAsync(this MostApiFactory factory, bool isOperator = false, string? password = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var user = User.Create($"user-{Guid.NewGuid():N}@example.com", "Test User", isOperator, time.GetUtcNow());
        ((IAppDbContext)db).Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        if (password is not null)
        {
            var accounts = scope.ServiceProvider.GetRequiredService<UserManager<UserAccount>>();
            var result = await accounts.CreateAsync(new UserAccount { Id = user.Id, UserName = user.Email, Email = user.Email }, password);
            result.Succeeded.ShouldBeTrue(string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        return user;
    }

    public static HttpClient CreateClientFor(this MostApiFactory factory, User user)
    {
        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<ITokenService>().CreateAccessToken(user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    /// <summary>HTTPS (the refresh cookie is Secure) and no automatic cookies, so tests control what is sent.</summary>
    public static HttpClient CreateHttpsClient(this WebApplicationFactory<Program> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
}
