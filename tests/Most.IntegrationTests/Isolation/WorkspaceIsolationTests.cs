using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Infrastructure.Context;
using Most.Infrastructure.DAL;
using Npgsql;

namespace Most.IntegrationTests.Isolation;

/// <summary>
/// Data saved in workspace A is never visible from workspace B, and workspace data cannot be read at all
/// without a workspace (the filter fails closed).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class WorkspaceIsolationTests(MostApiFactory factory) : IAsyncLifetime
{
    private static readonly Guid WorkspaceA = Guid.CreateVersion7();
    private static readonly Guid WorkspaceB = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = CreateContext(scope: null);
        await db.Database.EnsureCreatedAsync(Ct);

        // Inserts are not filtered; each note belongs to its own workspace.
        db.Notes.AddRange(
            new TestNote { WorkspaceId = WorkspaceA, Text = "A" },
            new TestNote { WorkspaceId = WorkspaceB, Text = "B" });
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task WorkspaceA_SeesOnlyItsOwnData()
    {
        await using var db = CreateContext(new WorkspaceScope(WorkspaceA, "A", WorkspaceRole.Owner));

        var notes = await db.Notes.ToListAsync(Ct);

        notes.ShouldNotBeEmpty();
        notes.ShouldAllBe(n => n.WorkspaceId == WorkspaceA);
    }

    [Fact]
    public async Task WorkspaceB_CannotReadWorkspaceANote_EvenById()
    {
        await using var setup = CreateContext(new WorkspaceScope(WorkspaceA, "A", WorkspaceRole.Owner));
        var noteOfA = await setup.Notes.FirstAsync(Ct);

        await using var db = CreateContext(new WorkspaceScope(WorkspaceB, "B", WorkspaceRole.Owner));

        (await db.Notes.FirstOrDefaultAsync(n => n.Id == noteOfA.Id, Ct)).ShouldBeNull();
        (await db.Notes.ToListAsync(Ct)).ShouldAllBe(n => n.WorkspaceId == WorkspaceB);
    }

    [Fact]
    public async Task WithoutWorkspace_QueryFailsInsteadOfReturningAllWorkspaces()
    {
        await using var db = CreateContext(WorkspaceScope.None);

        await Should.ThrowAsync<InvalidOperationException>(() => db.Notes.ToListAsync(Ct));
        await Should.ThrowAsync<InvalidOperationException>(() => db.Notes.CountAsync(Ct));
    }

    private IsolationTestDbContext CreateContext(WorkspaceScope? scope)
    {
        var context = new ExecutionContextAccessor();
        if (scope is not null)
        {
            context.SetWorkspace(scope, defaultLanguage: null);
        }

        var connectionString = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>()["Postgres:ConnectionString"])
        {
            Database = "most_isolation_tests"
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<IsolationTestDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new IsolationTestDbContext(options, context);
    }
}
