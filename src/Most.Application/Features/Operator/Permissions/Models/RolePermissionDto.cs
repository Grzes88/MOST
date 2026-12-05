using System.Linq.Expressions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;

namespace Most.Application.Features.Operator.Permissions.Models;

public sealed record RolePermissionDto(WorkspaceRole Role, Area Area, PermissionAction Action, bool IsAllowed)
{
    public static Expression<Func<RolePermission, RolePermissionDto>> AsDto =>
        p => new RolePermissionDto(p.Role, p.Area, p.Action, p.IsAllowed);
}
