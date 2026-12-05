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

/// <summary>
/// Adds an existing account, found by e-mail, to the current workspace with a role. Returns the membership id.
/// Accounts are created by the operator; until e-mail invitations exist, an owner can tell whether an address
/// has an account (404 <c>workspaces.account_not_found</c>).
/// </summary>
public static class AddMember
{
    public sealed record Command(string Email, WorkspaceRole Role) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Email)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(IdentityErrors.EmailRequired)
                .EmailAddress().WithErrorCode(IdentityErrors.EmailInvalid);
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

            var email = User.NormalizeEmail(command.Email);
            var userId = await db.Users
                .Where(u => u.Email == email)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException(WorkspacesErrors.AccountNotFound, ResourceNames.User, email);

            if (await db.WorkspaceMemberships.AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == userId, ct))
            {
                throw new ConflictException(WorkspacesErrors.AlreadyMember);
            }

            var membership = WorkspaceMembership.Create(workspaceId, userId, command.Role, time.GetUtcNow());
            db.WorkspaceMemberships.Add(membership);
            await db.SaveChangesAsync(ct);

            // No cache to clear: denials are never cached, so the new member gets access at once.
            return membership.Id;
        }
    }
}
