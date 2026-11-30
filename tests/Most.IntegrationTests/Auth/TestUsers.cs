using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Auth;

/// <summary>Creates users directly in the database and signs requests with tokens for them.</summary>
internal static class TestUsers
{
    public static async Task<User> CreateUserAsync(this MostApiFactory factory, bool isOperator = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var user = User.Create($"user-{Guid.NewGuid():N}@example.com", "Test User", isOperator, time.GetUtcNow());
        ((IAppDbContext)db).Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return user;
    }

    public static HttpClient CreateClientFor(this MostApiFactory factory, User user)
    {
        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<ITokenService>().CreateAccessToken(user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }
}
