using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Members.Commands;

/// <summary>Removes a member from the current workspace; the last owner cannot be removed.</summary>
public static class RemoveMember
{
    public sealed record Command(Guid MembershipId) : IRequest;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, IWorkspaceAccessCache cache)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var workspaceId = context.Workspace.Id;

            var membership = await db.WorkspaceMemberships
                .FirstOrDefaultAsync(m => m.Id == command.MembershipId && m.WorkspaceId == workspaceId, ct)
                ?? throw new NotFoundException<WorkspaceMembership>(command.MembershipId);

            if (membership.Role == WorkspaceRole.Owner)
            {
                OwnerRoleGuard.EnsureActorIsOwner(context);
            }

            var owners = await db.WorkspaceMemberships
                .CountAsync(m => m.WorkspaceId == workspaceId && m.Role == WorkspaceRole.Owner, ct);

            membership.EnsureCanBeRemoved(owners);
            db.WorkspaceMemberships.Remove(membership);
            await db.SaveChangesAsync(ct);

            cache.InvalidateMembership(workspaceId, membership.UserId);
        }
    }
}
