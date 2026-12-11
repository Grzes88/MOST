using Most.Core.Enums;

namespace Most.Application.Features.Identity.Account.Models;

/// <summary>
/// What the signed-in user may do in one workspace; the panel shows menus and buttons from it and builds the
/// workspace's addresses from <see cref="WorkspaceSlug"/>.
/// </summary>
public sealed record MyWorkspacePermissionsDto(
    Guid WorkspaceId,
    string WorkspaceName,
    string WorkspaceSlug,
    WorkspaceRole Role,
    IReadOnlyList<GrantedPermissionDto> Permissions);
