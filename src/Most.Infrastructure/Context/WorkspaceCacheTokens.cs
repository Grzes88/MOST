using System.Collections.Concurrent;
using Microsoft.Extensions.Primitives;

namespace Most.Infrastructure.Context;

/// <summary>
/// Cancellation tokens for cached entries: one per workspace (its data and all its memberships expire together)
/// and one for the role permission matrix (all roles expire together).
/// </summary>
internal sealed class WorkspaceCacheTokens
{
    // Workspace ids are never empty, so the empty id is free for the permission matrix.
    private static readonly Guid RolePermissionsKey = Guid.Empty;

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _sources = new();

    public IChangeToken For(Guid workspaceId) => TokenFor(workspaceId);

    public IChangeToken ForRolePermissions() => TokenFor(RolePermissionsKey);

    public void Invalidate(Guid workspaceId) => Cancel(workspaceId);

    public void InvalidateRolePermissions() => Cancel(RolePermissionsKey);

    private CancellationChangeToken TokenFor(Guid key)
        => new(_sources.GetOrAdd(key, _ => new CancellationTokenSource()).Token);

    private void Cancel(Guid key)
    {
        if (_sources.TryRemove(key, out var source))
        {
            source.Cancel();
            source.Dispose();
        }
    }
}
