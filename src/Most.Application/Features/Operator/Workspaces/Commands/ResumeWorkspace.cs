using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Exceptions;

namespace Most.Application.Features.Operator.Workspaces.Commands;

public static class ResumeWorkspace
{
    public sealed record Command(Guid Id) : IRequest;

    internal sealed class Handler(IAppDbContext db, IWorkspaceAccessCache cache) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var workspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == command.Id, ct)
                ?? throw new NotFoundException<Workspace>(command.Id);

            workspace.Resume();
            await db.SaveChangesAsync(ct);

            cache.InvalidateWorkspace(workspace.Id);
        }
    }
}
