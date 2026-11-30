namespace Most.Application.Abstractions;

/// <summary>
/// The execution context caches workspace data and memberships for a few minutes.
/// Handlers that change them call these methods after saving.
/// </summary>
public interface IWorkspaceAccessCache
{
    /// <summary>Workspace data changed (suspended, resumed, renamed): forget it and all its memberships.</summary>
    void InvalidateWorkspace(Guid workspaceId);

    /// <summary>One member's role changed or the member was removed.</summary>
    void InvalidateMembership(Guid workspaceId, Guid userId);
}
