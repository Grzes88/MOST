using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Operator.Permissions.Commands;

/// <summary>
/// Changes cells of the permission matrix. Takes effect on the next request (cache invalidated), no restart.
/// </summary>
public static class UpdateRolePermissions
{
    public sealed record Change(WorkspaceRole Role, Area Area, PermissionAction Action, bool IsAllowed);

    public sealed record Command(IReadOnlyList<Change> Changes) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Changes)
                .NotEmpty().WithErrorCode(WorkspacesErrors.PermissionChangesRequired);

            RuleForEach(x => x.Changes).SetValidator(new ChangeValidator());
        }
    }

    public sealed class ChangeValidator : AbstractValidator<Change>
    {
        public ChangeValidator()
        {
            RuleFor(c => c.Role).IsInEnum().WithErrorCode(WorkspacesErrors.RoleInvalid);
            RuleFor(c => c.Area).IsInEnum().WithErrorCode(WorkspacesErrors.PermissionInvalid);
            RuleFor(c => c.Action).IsInEnum().WithErrorCode(WorkspacesErrors.PermissionInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IWorkspaceAccessCache cache) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var roles = command.Changes.Select(c => c.Role).Distinct().ToList();
            var cells = await db.RolePermissions.Where(p => roles.Contains(p.Role)).ToListAsync(ct);

            // The matrix is complete (seeded with every role × area × action), so every change has its cell.
            foreach (var change in command.Changes)
            {
                cells.Single(p => p.Role == change.Role && p.Area == change.Area && p.Action == change.Action)
                    .SetAllowed(change.IsAllowed);
            }

            await db.SaveChangesAsync(ct);

            cache.InvalidateRolePermissions();
        }
    }
}
