using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Content;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;
using Most.Infrastructure.Auth;

namespace Most.Infrastructure.DAL;

/// <summary>
/// Not sealed only so integration tests can add a test-only <see cref="IWorkspaceOwned"/> entity
/// in a derived context and check the workspace filter without touching the production model.
/// </summary>
public class MostDbContext : IdentityUserContext<UserAccount, Guid>, IAppDbContext
{
    /// <summary>Name of the global query filter added to every <see cref="IWorkspaceOwned"/> entity.</summary>
    public const string WorkspaceFilter = "workspace";

    private static readonly PropertyInfo CurrentWorkspaceIdProperty =
        typeof(MostDbContext).GetProperty(nameof(CurrentWorkspaceId), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly IExecutionContext _executionContext;

    public MostDbContext(DbContextOptions<MostDbContext> options, IExecutionContext executionContext)
        : this((DbContextOptions)options, executionContext)
    {
    }

    protected MostDbContext(DbContextOptions options, IExecutionContext executionContext)
        : base(options)
    {
        _executionContext = executionContext;
    }

    // Identity's base class already has Users (accounts), so the domain users are exposed explicitly.
    DbSet<User> IAppDbContext.Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<WorkspaceMembership> WorkspaceMemberships => Set<WorkspaceMembership>();

    public DbSet<WorkspaceSite> WorkspaceSites => Set<WorkspaceSite>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<ContentItem> ContentItems => Set<ContentItem>();

    public DbSet<ContentCategory> ContentCategories => Set<ContentCategory>();

    public DbSet<ContentSlugRedirect> ContentSlugRedirects => Set<ContentSlugRedirect>();

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    /// <summary>
    /// Read by the workspace filter on every query. Throws outside a workspace, so a query on workspace data
    /// without a workspace fails closed instead of returning the data of all workspaces.
    /// </summary>
    private Guid CurrentWorkspaceId => _executionContext.Workspace.Id;

    Task<bool> IAppDbContext.CanConnectAsync(CancellationToken cancellationToken)
        => Database.CanConnectAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own model first, then our configurations rename its tables into the identity schema.
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(MostDbContext).Assembly);

        AddWorkspaceFilters(builder);
    }

    private void AddWorkspaceFilters(ModelBuilder builder)
    {
        var workspaceOwned = builder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && typeof(IWorkspaceOwned).IsAssignableFrom(t.ClrType))
            .ToList();

        // Typed as MostDbContext, so the private member is found also when a derived context builds the model.
        var currentWorkspaceId = Expression.Property(Expression.Constant(this, typeof(MostDbContext)), CurrentWorkspaceIdProperty);

        foreach (var entityType in workspaceOwned)
        {
            // e => e.WorkspaceId == this.CurrentWorkspaceId; EF re-reads the context member for every query.
            var entity = Expression.Parameter(entityType.ClrType, "e");
            var filter = Expression.Lambda(
                Expression.Equal(Expression.Property(entity, nameof(IWorkspaceOwned.WorkspaceId)), currentWorkspaceId),
                entity);

            builder.Entity(entityType.ClrType).HasQueryFilter(WorkspaceFilter, filter);
        }
    }
}
