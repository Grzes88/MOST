using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Operator.Permissions.Models;

namespace Most.Application.Features.Operator.Permissions.Queries;

/// <summary>
/// The whole permission matrix (roles × areas × actions). Not paged: it has a small, fixed size
/// and is edited as a whole in the Operator Center.
/// </summary>
public static class GetRolePermissions
{
    public sealed record Query : IRequest<IReadOnlyList<RolePermissionDto>>;

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, IReadOnlyList<RolePermissionDto>>
    {
        public async Task<IReadOnlyList<RolePermissionDto>> Handle(Query query, CancellationToken ct)
            => await db.RolePermissions
                .AsNoTracking()
                .OrderBy(p => p.Role)
                .ThenBy(p => p.Area)
                .ThenBy(p => p.Action)
                .Select(RolePermissionDto.AsDto)
                .ToListAsync(ct);
    }
}
