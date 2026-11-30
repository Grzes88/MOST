using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Workspaces;

/// <summary>
/// A user's role in a workspace. Not <c>IWorkspaceOwned</c>: memberships are read across workspaces
/// (e.g. the list in <c>GET me</c>), so queries filter them explicitly by user or workspace.
/// </summary>
public sealed class WorkspaceMembership
{
    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public Guid UserId { get; private set; }
    public WorkspaceRole Role { get; private set; }
    public bool RequiresPublishApproval { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private WorkspaceMembership() { } // EF Core

    public static WorkspaceMembership Create(Guid workspaceId, Guid userId, WorkspaceRole role, DateTimeOffset now)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        return new WorkspaceMembership
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            UserId = userId,
            Role = role,
            CreatedAt = now
        };
    }

    /// <summary>
    /// Changes the role. <paramref name="ownersInWorkspace"/> is the current number of owners in the workspace
    /// (including this member): the last owner cannot be demoted, a workspace always keeps one.
    /// </summary>
    public void ChangeRole(WorkspaceRole role, int ownersInWorkspace)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        if (role != WorkspaceRole.Owner)
        {
            EnsureNotLastOwner(ownersInWorkspace);
        }

        Role = role;
    }

    /// <summary>Call before removing the membership; the last owner cannot be removed.</summary>
    public void EnsureCanBeRemoved(int ownersInWorkspace) => EnsureNotLastOwner(ownersInWorkspace);

    public void SetRequiresPublishApproval(bool requiresApproval) => RequiresPublishApproval = requiresApproval;

    private void EnsureNotLastOwner(int ownersInWorkspace)
    {
        if (Role == WorkspaceRole.Owner && ownersInWorkspace <= 1)
        {
            throw new DomainException(WorkspacesErrors.LastOwner);
        }
    }
}
