using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Members.Commands;

/// <summary>Adds an existing user to the current workspace with a role. Returns the membership id.</summary>
public static class AddMember
{
    public sealed record Command(Guid UserId, WorkspaceRole Role) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.UserId)
                .NotEmpty().WithErrorCode(WorkspacesErrors.MemberRequired);
            RuleFor(x => x.Role)
                .IsInEnum().WithErrorCode(WorkspacesErrors.RoleInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time)
        : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            var workspaceId = context.Workspace.Id;

            if (command.Role == WorkspaceRole.Owner)
            {
                OwnerRoleGuard.EnsureActorIsOwner(context);
            }

            if (!await db.Users.AnyAsync(u => u.Id == command.UserId, ct))
            {
                throw new NotFoundException<User>(command.UserId);
            }

            if (await db.WorkspaceMemberships.AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == command.UserId, ct))
            {
                throw new ConflictException(WorkspacesErrors.AlreadyMember);
            }

            var membership = WorkspaceMembership.Create(workspaceId, command.UserId, command.Role, time.GetUtcNow());
            db.WorkspaceMemberships.Add(membership);
            await db.SaveChangesAsync(ct);

            // No cache to clear: denials are never cached, so the new member gets access at once.
            return membership.Id;
        }
    }
}
