using Most.Core.Enums;

namespace Most.Application.Features.Identity.Account.Models;

/// <summary>What the signed-in user may do in one workspace; the panel shows menus and buttons from it.</summary>
public sealed record MyWorkspacePermissionsDto(
    Guid WorkspaceId,
    string WorkspaceName,
    WorkspaceRole Role,
    IReadOnlyList<GrantedPermissionDto> Permissions);
