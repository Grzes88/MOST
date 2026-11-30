using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Context;

/// <summary>
/// Loads workspace data and memberships for the execution context, cached for five minutes.
/// Only facts are cached (the workspace, an existing membership); decisions are not: the operator rule
/// and denials are evaluated on every request, so losing the operator flag or gaining a membership acts at once.
/// </summary>
internal sealed class WorkspaceAccessStore(MostDbContext db, IMemoryCache cache, WorkspaceCacheTokens tokens)
    : IWorkspaceAccessCache
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<WorkspaceSnapshot?> GetWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        var key = WorkspaceKey(workspaceId);
        if (cache.TryGetValue(key, out WorkspaceSnapshot? cached))
        {
            return cached;
        }

        var workspace = await db.Workspaces
            .AsNoTracking()
            .Where(w => w.Id == workspaceId)
            .Select(w => new WorkspaceSnapshot(w.Id, w.Name, w.IsSuspended, w.DefaultLanguage))
            .FirstOrDefaultAsync(cancellationToken);

        if (workspace is not null)
        {
            cache.Set(key, workspace, Options(workspaceId));
        }

        return workspace;
    }

    public async Task<WorkspaceRole?> GetMemberRoleAsync(Guid workspaceId, Guid userId, CancellationToken cancellationToken)
    {
        var key = MembershipKey(workspaceId, userId);
        if (cache.TryGetValue(key, out WorkspaceRole cached))
        {
            return cached;
        }

        var role = await db.WorkspaceMemberships
            .AsNoTracking()
            .Where(m => m.WorkspaceId == workspaceId && m.UserId == userId)
            .Select(m => (WorkspaceRole?)m.Role)
            .FirstOrDefaultAsync(cancellationToken);

        if (role is not null)
        {
            cache.Set(key, role.Value, Options(workspaceId));
        }

        return role;
    }

    /// <summary>What <paramref name="role"/> may do, from the permission matrix (cached for all workspaces).</summary>
    public async Task<IReadOnlySet<(Area, PermissionAction)>> GetAllowedAsync(WorkspaceRole role, CancellationToken cancellationToken)
    {
        var key = RolePermissionsKey(role);
        if (cache.TryGetValue(key, out IReadOnlySet<(Area, PermissionAction)>? cached) && cached is not null)
        {
            return cached;
        }

        var allowed = await db.RolePermissions
            .AsNoTracking()
            .Where(p => p.Role == role && p.IsAllowed)
            .Select(p => new { p.Area, p.Action })
            .ToListAsync(cancellationToken);

        IReadOnlySet<(Area, PermissionAction)> permissions = allowed.Select(p => (p.Area, p.Action)).ToHashSet();
        cache.Set(key, permissions, new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheDuration)
            .AddExpirationToken(tokens.ForRolePermissions()));

        return permissions;
    }

    public void InvalidateWorkspace(Guid workspaceId) => tokens.Invalidate(workspaceId);

    public void InvalidateMembership(Guid workspaceId, Guid userId) => cache.Remove(MembershipKey(workspaceId, userId));

    public void InvalidateRolePermissions() => tokens.InvalidateRolePermissions();

    private MemoryCacheEntryOptions Options(Guid workspaceId)
        => new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(CacheDuration)
            .AddExpirationToken(tokens.For(workspaceId));

    private static string WorkspaceKey(Guid workspaceId) => $"execution-context:workspace:{workspaceId}";

    private static string RolePermissionsKey(WorkspaceRole role) => $"execution-context:role-permissions:{role}";

    private static string MembershipKey(Guid workspaceId, Guid userId)
        => $"execution-context:membership:{workspaceId}:{userId}";
}
