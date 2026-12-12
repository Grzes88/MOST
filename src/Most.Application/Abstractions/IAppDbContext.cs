using Microsoft.EntityFrameworkCore;
using Most.Core.Entities.Content;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;

namespace Most.Application.Abstractions;

/// <summary>
/// Data access for handlers. Exposes entity sets and only the database operations handlers need,
/// never the whole <c>DatabaseFacade</c> (migrations, raw SQL and transactions stay in Infrastructure).
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Workspace> Workspaces { get; }

    DbSet<WorkspaceMembership> WorkspaceMemberships { get; }

    DbSet<WorkspaceSite> WorkspaceSites { get; }

    DbSet<RolePermission> RolePermissions { get; }

    DbSet<ContentItem> ContentItems { get; }

    DbSet<ContentCategory> ContentCategories { get; }

    DbSet<ContentSlugRedirect> ContentSlugRedirects { get; }

    DbSet<MediaAsset> MediaAssets { get; }

    Task<bool> CanConnectAsync(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
