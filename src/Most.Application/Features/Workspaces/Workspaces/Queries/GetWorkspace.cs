using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Workspaces.Workspaces.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Workspaces.Queries;

/// <summary>The current workspace (from the route, checked by the workspace middleware).</summary>
public static class GetWorkspace
{
    public sealed record Query : IRequest<WorkspaceDto>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context) : IRequestHandler<Query, WorkspaceDto>
    {
        public async Task<WorkspaceDto> Handle(Query query, CancellationToken ct)
            => await db.Workspaces
                   .AsNoTracking()
                   .Where(w => w.Id == context.Workspace.Id)
                   .Select(WorkspaceDto.AsDto)
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<Workspace>(context.Workspace.Id);
    }
}
