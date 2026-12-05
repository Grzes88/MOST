using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.IntegrationTests.Auth;
using Npgsql;

namespace Most.IntegrationTests.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class WorkspacePersistenceTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Slug_IsUnique()
    {
        var slug = $"slug-{Guid.NewGuid():N}";
        await SaveAsync(db => db.Workspaces.Add(Workspace.Create("Pierwsza", slug, null, "pl", false, DateTimeOffset.UtcNow)));

        var duplicate = await Should.ThrowAsync<DbUpdateException>(() =>
            SaveAsync(db => db.Workspaces.Add(Workspace.Create("Druga", slug, null, "pl", false, DateTimeOffset.UtcNow))));

        duplicate.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Membership_IsUniquePerWorkspaceAndUser()
    {
        var user = await factory.CreateUserAsync();
        var workspace = Workspace.Create("Moja Kuchnia", $"slug-{Guid.NewGuid():N}", null, "pl", false, DateTimeOffset.UtcNow);
        await SaveAsync(db =>
        {
            db.Workspaces.Add(workspace);
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, user.Id, WorkspaceRole.Owner, DateTimeOffset.UtcNow));
        });

        await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(db =>
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, user.Id, WorkspaceRole.Viewer, DateTimeOffset.UtcNow))));
    }

    [Fact]
    public async Task Membership_RequiresExistingUser()
    {
        var workspace = Workspace.Create("Moja Kuchnia", $"slug-{Guid.NewGuid():N}", null, "pl", false, DateTimeOffset.UtcNow);
        await SaveAsync(db => db.Workspaces.Add(workspace));

        await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(db =>
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, Guid.CreateVersion7(), WorkspaceRole.Owner, DateTimeOffset.UtcNow))));
    }

    private async Task SaveAsync(Action<IAppDbContext> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        change(db);
        await db.SaveChangesAsync(Ct);
    }
}
