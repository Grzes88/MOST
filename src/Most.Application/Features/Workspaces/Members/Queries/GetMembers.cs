using FluentValidation;
using MediatR;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Workspaces.Members.Models;
using Most.Core.Errors;

namespace Most.Application.Features.Workspaces.Members.Queries;

/// <summary>Members of the current workspace, sorted by name.</summary>
public static class GetMembers
{
    public sealed record Query(int Page = 1, int PageSize = 50) : IRequest<PagedResult<MemberDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Page)
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, QueryableExtensions.MaxPageSize).WithErrorCode(CommonErrors.PageSizeInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context)
        : IRequestHandler<Query, PagedResult<MemberDto>>
    {
        public Task<PagedResult<MemberDto>> Handle(Query query, CancellationToken ct)
        {
            var workspaceId = context.Workspace.Id;

            // Memberships are not workspace-filtered, so the current workspace is applied explicitly.
            return (
                    from m in db.WorkspaceMemberships
                    join u in db.Users on m.UserId equals u.Id
                    where m.WorkspaceId == workspaceId
                    select new { Membership = m, User = u })
                .OrderBy(x => x.User.DisplayName)
                .ThenBy(x => x.Membership.Id)
                .ToPagedResultAsync(
                    x => new MemberDto(
                        x.Membership.Id,
                        x.User.Id,
                        x.User.Email,
                        x.User.DisplayName,
                        x.Membership.Role,
                        x.Membership.RequiresPublishApproval,
                        x.Membership.CreatedAt),
                    query.Page,
                    query.PageSize,
                    ct);
        }
    }
}
