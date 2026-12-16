using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Operator.Workspaces.Commands;

/// <summary>
/// Sets or removes the domain of a workspace's blog. Operator only: the client sees the domain read-only, because
/// it decides where the blog answers (DNS, certificate). A domain belongs to one workspace (409 otherwise).
/// </summary>
public static class ChangeWorkspaceSiteDomain
{
    /// <param name="Domain">Host name only, e.g. <c>rondelek.goodpages.eu</c>; empty removes it.</param>
    public sealed record Command(Guid WorkspaceId, string? Domain) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Domain)
                .Must(domain => WorkspaceSite.NormalizeDomain(domain) is not { } normalized || WorkspaceSite.IsValidDomain(normalized))
                .WithErrorCode(WorkspacesErrors.SiteDomainInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, ISiteRebuildTrigger rebuild, TimeProvider time) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == command.WorkspaceId, ct)
                ?? throw new NotFoundException<Workspace>(command.WorkspaceId);

            var domain = WorkspaceSite.NormalizeDomain(command.Domain);
            if (domain is not null
                && await db.WorkspaceSites.IgnoreQueryFilters().AnyAsync(s => s.Domain == domain && s.WorkspaceId != workspace.Id, ct))
            {
                throw new ConflictException(WorkspacesErrors.SiteDomainTaken);
            }

            var now = time.GetUtcNow();
            var site = await db.WorkspaceSites.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.WorkspaceId == workspace.Id, ct);
            if (site is null)
            {
                site = WorkspaceSite.Create(workspace.Id, workspace.Name, now);
                db.WorkspaceSites.Add(site);
            }

            site.ChangeDomain(domain, now);
            await db.SaveChangesAsync(ct);

            // Canonical addresses and the sitemap use the domain.
            await rebuild.RequestAsync(workspace.Id, ct);
        }
    }
}
