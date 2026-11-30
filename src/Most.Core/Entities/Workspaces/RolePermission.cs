using Most.Core.Enums;

namespace Most.Core.Entities.Workspaces;

/// <summary>
/// One cell of the permission matrix: may <see cref="Role"/> do <see cref="Action"/> in <see cref="Area"/>.
/// The operator is not a role here; they may do everything.
/// </summary>
public sealed class RolePermission
{
    public WorkspaceRole Role { get; private set; }
    public Area Area { get; private set; }
    public PermissionAction Action { get; private set; }
    public bool IsAllowed { get; private set; }

    private RolePermission() { } // EF Core

    public static RolePermission Create(WorkspaceRole role, Area area, PermissionAction action, bool isAllowed)
    {
        if (!Enum.IsDefined(role) || !Enum.IsDefined(area) || !Enum.IsDefined(action))
        {
            throw new ArgumentOutOfRangeException(nameof(role), "Unknown role, area or action.");
        }

        return new RolePermission { Role = role, Area = area, Action = action, IsAllowed = isAllowed };
    }

    public void SetAllowed(bool isAllowed) => IsAllowed = isAllowed;
}
