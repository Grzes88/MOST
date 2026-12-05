using Most.Core.Entities.Workspaces;
using Most.Core.Enums;

namespace Most.UnitTests.Domain.Workspaces;

public sealed class RolePermissionTests
{
    [Fact]
    public void DefaultMatrix_IsComplete()
        => DefaultRolePermissions.All.Count.ShouldBe(
            Enum.GetValues<WorkspaceRole>().Length * Enum.GetValues<Area>().Length * Enum.GetValues<PermissionAction>().Length);

    [Theory]
    [InlineData(WorkspaceRole.Owner, Area.Members, PermissionAction.Delete, true)]
    [InlineData(WorkspaceRole.Editor, Area.Members, PermissionAction.Delete, false)]
    [InlineData(WorkspaceRole.Editor, Area.Content, PermissionAction.Edit, true)]
    [InlineData(WorkspaceRole.Editor, Area.Content, PermissionAction.Publish, false)]
    [InlineData(WorkspaceRole.Viewer, Area.Content, PermissionAction.View, true)]
    [InlineData(WorkspaceRole.Viewer, Area.Videos, PermissionAction.View, false)]
    [InlineData(WorkspaceRole.Viewer, Area.Reports, PermissionAction.View, true)]
    [InlineData(WorkspaceRole.Editor, Area.Reports, PermissionAction.View, false)]
    [InlineData(WorkspaceRole.Owner, Area.Settings, PermissionAction.Edit, true)]
    [InlineData(WorkspaceRole.Owner, Area.Settings, PermissionAction.Delete, false)]
    [InlineData(WorkspaceRole.Editor, Area.Site, PermissionAction.Edit, true)]
    [InlineData(WorkspaceRole.Owner, Area.Site, PermissionAction.Delete, false)]
    public void DefaultMatrix_FollowsSpec(WorkspaceRole role, Area area, PermissionAction action, bool expected)
    {
        DefaultRolePermissions.IsAllowed(role, area, action).ShouldBe(expected);
        DefaultRolePermissions.All.Single(p => p.Role == role && p.Area == area && p.Action == action).IsAllowed.ShouldBe(expected);
    }

    [Fact]
    public void SetAllowed_ChangesCell()
    {
        var permission = RolePermission.Create(WorkspaceRole.Viewer, Area.Site, PermissionAction.Publish, false);

        permission.SetAllowed(true);

        permission.IsAllowed.ShouldBeTrue();
    }
}
