using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Workspaces.Commands;

/// <summary>Changes the name, industry and default language of the current workspace.</summary>
public static class UpdateWorkspace
{
    public sealed record Command(string Name, string? Industry, string DefaultLanguage) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator(ISupportedLanguages languages)
        {
            RuleFor(x => x.Name)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(WorkspacesErrors.NameRequired)
                .Length(Workspace.NameMinLength, Workspace.NameMaxLength).WithErrorCode(WorkspacesErrors.NameLength);

            RuleFor(x => x.Industry)
                .MaximumLength(Workspace.IndustryMaxLength).WithErrorCode(WorkspacesErrors.IndustryTooLong);

            RuleFor(x => x.DefaultLanguage)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(WorkspacesErrors.DefaultLanguageInvalid)
                .Must(languages.IsSupported).WithErrorCode(WorkspacesErrors.DefaultLanguageInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, IWorkspaceAccessCache cache)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var workspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == context.Workspace.Id, ct)
                ?? throw new NotFoundException<Workspace>(context.Workspace.Id);

            workspace.Rename(command.Name, command.Industry);
            workspace.ChangeDefaultLanguage(command.DefaultLanguage);
            await db.SaveChangesAsync(ct);

            // Name and language are cached in the execution context of every member.
            cache.InvalidateWorkspace(workspace.Id);
        }
    }
}
