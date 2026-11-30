using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Isolation;

/// <summary>
/// The production context plus one test-only <see cref="TestNote"/>. It inherits OnModelCreating, so the
/// note gets exactly the workspace filter production entities get. Used on a separate database (EnsureCreated).
/// </summary>
public sealed class IsolationTestDbContext(DbContextOptions<IsolationTestDbContext> options, IExecutionContext context)
    : MostDbContext(options, context)
{
    public DbSet<TestNote> Notes => Set<TestNote>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Added before the base model, so the base adds the workspace filter to it like to any IWorkspaceOwned entity.
        builder.Entity<TestNote>(note =>
        {
            note.ToTable("test_notes", "isolation_tests");
            note.Property(n => n.Text).HasMaxLength(200);
        });

        base.OnModelCreating(builder);
    }
}
