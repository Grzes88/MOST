using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Enums;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public sealed class ExecutionContextTests(MostApiFactory factory)
{
    [Fact]
    public async Task SignedInUser_BecomesActor()
    {
        var user = await factory.CreateUserAsync();
        using var client = factory.CreateClientFor(user);

        var actor = await client.GetFromJsonAsync<Actor>(
            new Uri("/api/test/whoami", UriKind.Relative),
            TestJson.Options,
            TestContext.Current.CancellationToken);

        actor.ShouldBe(new Actor(user.Id, ActorKind.User, user.DisplayName));
    }

    [Fact]
    public async Task OperatorFlag_ComesFromDatabaseNotToken()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = await factory.CreateUserAsync(isOperator: false);
        using var client = factory.CreateClientFor(user);
        (await client.GetFromJsonAsync<Actor>(new Uri("/api/test/whoami", UriKind.Relative), TestJson.Options, ct))!.Kind.ShouldBe(ActorKind.User);

        // Same token, flag changed in the database and cache invalidated: the actor follows the database.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();
            await ((IAppDbContext)db).Users
                .Where(u => u.Id == user.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOperator, true), ct);
            scope.ServiceProvider.GetRequiredService<IUserContextCache>().Invalidate(user.Id);
        }

        (await client.GetFromJsonAsync<Actor>(new Uri("/api/test/whoami", UriKind.Relative), TestJson.Options, ct))!.Kind.ShouldBe(ActorKind.Operator);
    }

    [Fact]
    public async Task ValidTokenForMissingUser_IsUnauthorized()
    {
        var ghost = User.Create("ghost@example.com", "Ghost", false, DateTimeOffset.UtcNow);
        using var client = factory.CreateClientFor(ghost);

        using var response = await client.GetAsync(new Uri("/api/test/whoami", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
