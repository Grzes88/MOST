using MediatR;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Enums;

namespace Most.Application.Features.Identity.Account.Queries;

/// <summary>
/// The actor's role and allowed area × action pairs in the workspace from the route. Computed with
/// <see cref="IExecutionContext.Can"/>, so it matches exactly what the API enforces (the operator gets everything).
/// </summary>
public static class GetMyWorkspacePermissions
{
    public sealed record Query : IRequest<MyWorkspacePermissionsDto>;

    internal sealed class Handler(IExecutionContext context) : IRequestHandler<Query, MyWorkspacePermissionsDto>
    {
        public Task<MyWorkspacePermissionsDto> Handle(Query query, CancellationToken ct)
        {
            var permissions =
                (from area in Enum.GetValues<Area>()
                 from action in Enum.GetValues<PermissionAction>()
                 where context.Can(area, action)
                 select new GrantedPermissionDto(area, action))
                .ToList();

            return Task.FromResult(new MyWorkspacePermissionsDto(
                context.Workspace.Id,
                context.Workspace.Name,
                context.Workspace.Role,
                permissions));
        }
    }
}
