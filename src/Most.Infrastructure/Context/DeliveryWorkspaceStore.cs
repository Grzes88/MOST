using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Most.Core.Entities.Workspaces;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Context;

/// <summary>
/// Finds the workspace of a Delivery API request by its slug, cached for five minutes. The entry expires together
/// with the workspace's other cached data (<see cref="WorkspaceCacheTokens"/>), so suspending acts at once.
/// Unknown slugs are not cached: random addresses must not fill the memory.
/// Spec 006 adds lookup by the blog's domain here; handlers stay as they are.
/// </summary>
internal sealed class DeliveryWorkspaceStore(MostDbContext db, IMemoryCache cache, WorkspaceCacheTokens tokens)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<DeliveryWorkspaceSnapshot?> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var normalized = Workspace.NormalizeSlug(slug);
        if (!Workspace.IsValidSlug(normalized))
        {
            return null;
        }

        var key = SlugKey(normalized);
        if (cache.TryGetValue(key, out DeliveryWorkspaceSnapshot? cached))
        {
            return cached;
        }

        var workspace = await db.Workspaces
            .AsNoTracking()
            .Where(w => w.Slug == normalized)
            .Select(w => new DeliveryWorkspaceSnapshot(w.Id, w.Name, w.IsSuspended, w.IsDemo))
            .FirstOrDefaultAsync(cancellationToken);

        if (workspace is not null)
        {
            cache.Set(key, workspace, new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(CacheDuration)
                .AddExpirationToken(tokens.For(workspace.Id)));
        }

        return workspace;
    }

    private static string SlugKey(string slug) => $"delivery:workspace-slug:{slug}";
}
