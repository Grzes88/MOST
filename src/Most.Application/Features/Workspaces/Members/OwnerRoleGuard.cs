using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Members;

/// <summary>
/// Granting, taking away or removing the Owner role is reserved for owners (the operator works as Owner).
/// Checked in the handlers on top of the permission matrix, so changing the matrix cannot open it to others.
/// </summary>
internal static class OwnerRoleGuard
{
    public static void EnsureActorIsOwner(IExecutionContext context)
    {
        if (context.Workspace.Role != WorkspaceRole.Owner)
        {
            throw new ForbiddenException(WorkspacesErrors.OwnerRoleRequired);
        }
    }
}
