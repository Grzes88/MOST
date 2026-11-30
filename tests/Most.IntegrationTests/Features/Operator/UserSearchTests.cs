using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Operator.Users.Models;
using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Features.Operator;

[Collection(ApiCollection.Name)]
public sealed class UserSearchTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_FindsByEmailOrName_AndPages()
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        await AddUserAsync($"anna.{marker}@example.com", "Anna Nowak");
        await AddUserAsync($"piotr@{marker}.example.com", "Piotr Kowalski");
        await AddUserAsync($"kasia-{Guid.NewGuid():N}@example.com", $"Kasia {marker.ToUpperInvariant()}");
        using var client = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        var all = await SearchAsync(client, marker);
        var byName = await SearchAsync(client, $"KASIA {marker}");
        var paged = await SearchAsync(client, marker, page: 2, pageSize: 2);

        all.TotalCount.ShouldBe(3);
        all.Items.Select(u => u.DisplayName).ShouldBe(["Anna Nowak", $"Kasia {marker.ToUpperInvariant()}", "Piotr Kowalski"]);
        byName.Items.ShouldHaveSingleItem().DisplayName.ShouldStartWith("Kasia");
        paged.Items.ShouldHaveSingleItem().DisplayName.ShouldBe("Piotr Kowalski");
    }

    [Fact]
    public async Task NonOperator_CannotSearch()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var response = await client.GetAsync(new Uri("/api/operator/users", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct))!.Code.ShouldBe(IdentityErrors.OperatorOnly);
    }

    private async Task AddUserAsync(string email, string displayName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        db.Users.Add(User.Create(email, displayName, false, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<PagedResult<UserListItemDto>> SearchAsync(HttpClient client, string search, int page = 1, int pageSize = 20)
        => (await client.GetFromJsonAsync<PagedResult<UserListItemDto>>(
            new Uri($"/api/operator/users?search={Uri.EscapeDataString(search)}&page={page}&pageSize={pageSize}", UriKind.Relative),
            TestJson.Options,
            Ct))!;
}
