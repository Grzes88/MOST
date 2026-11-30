using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Members.Commands;

/// <summary>Changes a member's role and publish approval; the last owner cannot be demoted.</summary>
public static class ChangeMemberRole
{
    /// <param name="MembershipId">Set from the route by the controller; a value in the body is ignored.</param>
    public sealed record Command(Guid MembershipId, WorkspaceRole Role, bool RequiresPublishApproval) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Role)
                .IsInEnum().WithErrorCode(WorkspacesErrors.RoleInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, IWorkspaceAccessCache cache)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var workspaceId = context.Workspace.Id;

            // Looked up within the current workspace only: an id from another workspace is "not found".
            var membership = await db.WorkspaceMemberships
                .FirstOrDefaultAsync(m => m.Id == command.MembershipId && m.WorkspaceId == workspaceId, ct)
                ?? throw new NotFoundException<WorkspaceMembership>(command.MembershipId);

            // Granting the Owner role or changing an owner (also oneself) is for owners only.
            if (command.Role == WorkspaceRole.Owner || membership.Role == WorkspaceRole.Owner)
            {
                OwnerRoleGuard.EnsureActorIsOwner(context);
            }

            var owners = await db.WorkspaceMemberships
                .CountAsync(m => m.WorkspaceId == workspaceId && m.Role == WorkspaceRole.Owner, ct);

            membership.ChangeRole(command.Role, owners);
            membership.SetRequiresPublishApproval(command.RequiresPublishApproval);
            await db.SaveChangesAsync(ct);

            cache.InvalidateMembership(workspaceId, membership.UserId);
        }
    }
}
