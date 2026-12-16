using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Operator.Workspaces.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Exceptions;

namespace Most.Application.Features.Operator.Workspaces.Queries;

/// <summary>
/// A workspace by its slug, so the panel can open <c>/{slug}</c> for an operator who is not a member
/// (members find the slug in <c>GET api/account/me</c>).
/// </summary>
public static class GetWorkspaceBySlug
{
    public sealed record Query(string Slug) : IRequest<WorkspaceListItemDto>;

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, WorkspaceListItemDto>
    {
        public async Task<WorkspaceListItemDto> Handle(Query query, CancellationToken ct)
        {
            var slug = Workspace.NormalizeSlug(query.Slug);
            return await db.Workspaces
                       .AsNoTracking()
                       .Where(w => w.Slug == slug)
                       .Select(WorkspaceListItemDto.AsDto(db.WorkspaceSites.IgnoreQueryFilters()))
                       .FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException<Workspace>(slug);
        }
    }
}
