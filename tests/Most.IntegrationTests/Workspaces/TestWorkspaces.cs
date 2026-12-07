using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;

namespace Most.IntegrationTests.Workspaces;

/// <summary>Creates workspaces and memberships directly in the database.</summary>
internal static class TestWorkspaces
{
    public static async Task<Workspace> CreateWorkspaceAsync(
        this MostApiFactory factory,
        string defaultLanguage = "pl",
        bool suspended = false,
        bool demo = false,
        params (User User, WorkspaceRole Role)[] members)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var workspace = Workspace.Create("Test Workspace", $"ws-{Guid.NewGuid():N}", null, defaultLanguage, demo, now);
        if (suspended)
        {
            workspace.Suspend();
        }

        db.Workspaces.Add(workspace);
        foreach (var (user, role) in members)
        {
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, user.Id, role, now));
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return workspace;
    }

    /// <summary>Changes the database only; the caller decides whether to invalidate the cache.</summary>
    public static async Task SetSuspendedAsync(this MostApiFactory factory, Guid workspaceId, bool suspended)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        await db.Workspaces
            .Where(w => w.Id == workspaceId)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.IsSuspended, suspended), TestContext.Current.CancellationToken);
    }

    public static async Task InvalidateWorkspaceAsync(this MostApiFactory factory, Guid workspaceId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IWorkspaceAccessCache>().InvalidateWorkspace(workspaceId);
    }
}
