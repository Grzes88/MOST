using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Operator.Workspaces.Commands;

/// <summary>Creates a workspace together with the Owner membership of the given user.</summary>
public static class CreateWorkspace
{
    public sealed record Command(
        string Name,
        string Slug,
        string? Industry,
        string? DefaultLanguage,
        bool IsDemo,
        Guid OwnerUserId) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator(ISupportedLanguages languages)
        {
            // Stop after the first failure: an empty name gets "required", not also the length message.
            RuleFor(x => x.Name)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(WorkspacesErrors.NameRequired)
                .Length(Workspace.NameMinLength, Workspace.NameMaxLength).WithErrorCode(WorkspacesErrors.NameLength);

            RuleFor(x => x.Slug)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(WorkspacesErrors.SlugInvalid)
                .Must(slug => Workspace.IsValidSlug(Workspace.NormalizeSlug(slug))).WithErrorCode(WorkspacesErrors.SlugInvalid)
                .Must(slug => !WorkspaceReservedSlugs.Contains(Workspace.NormalizeSlug(slug))).WithErrorCode(WorkspacesErrors.SlugReserved);

            RuleFor(x => x.Industry)
                .MaximumLength(Workspace.IndustryMaxLength).WithErrorCode(WorkspacesErrors.IndustryTooLong);

            RuleFor(x => x.DefaultLanguage)
                .Must(language => language is null || languages.IsSupported(language))
                .WithErrorCode(WorkspacesErrors.DefaultLanguageInvalid);

            RuleFor(x => x.OwnerUserId)
                .NotEmpty().WithErrorCode(WorkspacesErrors.OwnerRequired);
        }
    }

    internal sealed class Handler(IAppDbContext db, ISupportedLanguages languages, TimeProvider time)
        : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            if (!await db.Users.AnyAsync(u => u.Id == command.OwnerUserId, ct))
            {
                throw new NotFoundException<User>(command.OwnerUserId);
            }

            var slug = Workspace.NormalizeSlug(command.Slug);
            if (await db.Workspaces.AnyAsync(w => w.Slug == slug, ct))
            {
                throw new ConflictException(WorkspacesErrors.SlugTaken);
            }

            var now = time.GetUtcNow();
            var workspace = Workspace.Create(
                command.Name,
                slug,
                command.Industry,
                command.DefaultLanguage ?? languages.DefaultLanguage,
                command.IsDemo,
                now);

            db.Workspaces.Add(workspace);
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, command.OwnerUserId, WorkspaceRole.Owner, now));
            await db.SaveChangesAsync(ct);

            return workspace.Id;
        }
    }
}
