using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Workspaces.Site.Models;

namespace Most.Application.Features.Workspaces.Site.Queries;

/// <summary>Site settings of the current workspace; defaults when it has never saved them.</summary>
public static class GetWorkspaceSite
{
    public sealed record Query : IRequest<WorkspaceSiteDto>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context) : IRequestHandler<Query, WorkspaceSiteDto>
    {
        public async Task<WorkspaceSiteDto> Handle(Query query, CancellationToken ct)
            => await db.WorkspaceSites
                   .AsNoTracking()
                   .Select(WorkspaceSiteDto.AsDto)
                   .FirstOrDefaultAsync(ct)
               ?? WorkspaceSiteDto.Default(context.Workspace.Name);
    }
}
