namespace Most.Application.Abstractions;

/// <summary>
/// The execution context caches workspace data, memberships and role permissions for a few minutes.
/// Handlers that change them call these methods after saving.
/// </summary>
public interface IWorkspaceAccessCache
{
    /// <summary>Workspace data changed (suspended, resumed, renamed): forget it and all its memberships.</summary>
    void InvalidateWorkspace(Guid workspaceId);

    /// <summary>One member's role changed or the member was removed.</summary>
    void InvalidateMembership(Guid workspaceId, Guid userId);

    /// <summary>The permission matrix changed: forget the permissions of every role.</summary>
    void InvalidateRolePermissions();
}
