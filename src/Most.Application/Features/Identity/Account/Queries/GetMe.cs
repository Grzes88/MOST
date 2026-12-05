using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Entities.Identity;
using Most.Core.Exceptions;

namespace Most.Application.Features.Identity.Account.Queries;

/// <summary>
/// The signed-in user with the workspaces they are a member of. The operator sees only their own
/// memberships here; all workspaces are listed in the Operator Center.
/// </summary>
public static class GetMe
{
    public sealed record Query : IRequest<MeDto>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context) : IRequestHandler<Query, MeDto>
    {
        public async Task<MeDto> Handle(Query query, CancellationToken ct)
        {
            var userId = context.Actor.Id;

            var me = await db.Users
                         .AsNoTracking()
                         .Where(u => u.Id == userId)
                         .Select(MeDto.AsDto)
                         .FirstOrDefaultAsync(ct)
                     ?? throw new NotFoundException<User>(userId);

            // Memberships are not workspace-filtered, so they are filtered explicitly by the user here.
            // Sorted before the projection: EF cannot order by a member of a DTO built with a constructor.
            var workspaces = await (
                    from m in db.WorkspaceMemberships.AsNoTracking()
                    join w in db.Workspaces.AsNoTracking() on m.WorkspaceId equals w.Id
                    where m.UserId == userId
                    orderby w.Name
                    select new MeWorkspaceDto(w.Id, w.Name, w.Slug, m.Role, w.IsSuspended))
                .ToListAsync(ct);

            return me with { Workspaces = workspaces };
        }
    }
}
