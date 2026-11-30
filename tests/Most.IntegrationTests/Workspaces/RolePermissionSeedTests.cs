using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;

namespace Most.IntegrationTests.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class RolePermissionSeedTests(MostApiFactory factory)
{
    [Fact]
    public async Task Migration_SeedsDefaultMatrix()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var stored = await db.RolePermissions.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);

        stored.Count.ShouldBe(DefaultRolePermissions.All.Count);

        // Tests that change cells (OwnerRoleTests, RolePermissionManagementTests) restore them when they finish;
        // the shared collection runs tests one at a time, so here Members and Settings match the spec exactly.
        foreach (var permission in stored.Where(p => p.Area is Area.Members or Area.Settings))
        {
            permission.IsAllowed.ShouldBe(
                DefaultRolePermissions.IsAllowed(permission.Role, permission.Area, permission.Action),
                $"{permission.Role} {permission.Area} {permission.Action}");
        }
    }
}
