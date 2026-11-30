using Most.Core.Enums;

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

    /// <summary>The "at least one owner" rule needs all members and is checked by the caller (spec 002c).</summary>
    public void ChangeRole(WorkspaceRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        Role = role;
    }
}
