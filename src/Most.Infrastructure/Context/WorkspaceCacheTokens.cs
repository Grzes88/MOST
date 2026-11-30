using System.Collections.Concurrent;
using Microsoft.Extensions.Primitives;

namespace Most.Infrastructure.Context;

/// <summary>
/// One cancellation token per workspace: every cached entry of a workspace (its data and all memberships)
/// expires together when the workspace is invalidated.
/// </summary>
internal sealed class WorkspaceCacheTokens
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _sources = new();

    public IChangeToken For(Guid workspaceId)
        => new CancellationChangeToken(_sources.GetOrAdd(workspaceId, _ => new CancellationTokenSource()).Token);

    public void Invalidate(Guid workspaceId)
    {
        if (_sources.TryRemove(workspaceId, out var source))
        {
            source.Cancel();
            source.Dispose();
        }
    }
}
