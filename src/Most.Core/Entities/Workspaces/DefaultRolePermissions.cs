using Most.Core.Enums;

namespace Most.Core.Entities.Workspaces;

/// <summary>
/// The default permission matrix from spec 002 (seeded by a migration; the operator may change it later).
/// Contains every role × area × action, allowed or not, so the matrix is always complete.
/// </summary>
public static class DefaultRolePermissions
{
    private const PermissionAction V = PermissionAction.View;
    private const PermissionAction C = PermissionAction.Create;
    private const PermissionAction E = PermissionAction.Edit;
    private const PermissionAction P = PermissionAction.Publish;
    private const PermissionAction D = PermissionAction.Delete;

    private static readonly Dictionary<(WorkspaceRole Role, Area Area), PermissionAction[]> Allowed = new()
    {
        [(WorkspaceRole.Owner, Area.Content)] = [V, C, E, P, D],
        [(WorkspaceRole.Editor, Area.Content)] = [V, C, E],
        [(WorkspaceRole.Viewer, Area.Content)] = [V],

        [(WorkspaceRole.Owner, Area.Publications)] = [V, C, E, P, D],
        [(WorkspaceRole.Editor, Area.Publications)] = [V, C, E],
        [(WorkspaceRole.Viewer, Area.Publications)] = [V],

        [(WorkspaceRole.Owner, Area.Channels)] = [V, E],

        [(WorkspaceRole.Owner, Area.Videos)] = [V, C, E, P, D],
        [(WorkspaceRole.Editor, Area.Videos)] = [V, C, E],

        [(WorkspaceRole.Owner, Area.Analytics)] = [V],
        [(WorkspaceRole.Editor, Area.Analytics)] = [V],
        [(WorkspaceRole.Viewer, Area.Analytics)] = [V],

        [(WorkspaceRole.Owner, Area.Reports)] = [V, C, P],
        [(WorkspaceRole.Viewer, Area.Reports)] = [V],

        [(WorkspaceRole.Owner, Area.Partners)] = [V, C, E, D],

        [(WorkspaceRole.Owner, Area.Members)] = [V, C, E, D],

        [(WorkspaceRole.Owner, Area.Settings)] = [V, E],

        [(WorkspaceRole.Owner, Area.Site)] = [V, C, E, P],
        [(WorkspaceRole.Editor, Area.Site)] = [V, E],
    };

    public static IReadOnlyList<RolePermission> All { get; } =
    [
        .. from role in Enum.GetValues<WorkspaceRole>()
           from area in Enum.GetValues<Area>()
           from action in Enum.GetValues<PermissionAction>()
           select RolePermission.Create(role, area, action, IsAllowed(role, area, action))
    ];

    public static bool IsAllowed(WorkspaceRole role, Area area, PermissionAction action)
        => Allowed.TryGetValue((role, area), out var actions) && actions.Contains(action);
}
