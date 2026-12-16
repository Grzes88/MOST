using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Operator.Workspaces.Models;
using Most.Core.Common;
using Most.Core.Errors;

namespace Most.Application.Features.Operator.Workspaces.Queries;

/// <summary>All workspaces for the Operator Center, searched by name or slug.</summary>
public static class GetWorkspaces
{
    public sealed record Query(string? Search, int Page = 1, int PageSize = 20) : IRequest<PagedResult<WorkspaceListItemDto>>;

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

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, PagedResult<WorkspaceListItemDto>>
    {
        public Task<PagedResult<WorkspaceListItemDto>> Handle(Query query, CancellationToken ct)
        {
            var term = query.Search.IsSet() ? query.Search.Trim().ToLowerInvariant() : null;

            return db.Workspaces
                .AsNoTracking()
                .WhereIf(term is not null, w => w.Name.ToLower().Contains(term!) || w.Slug.Contains(term!))
                .OrderBy(w => w.Name)
                .ThenBy(w => w.Id)
                .ToPagedResultAsync(WorkspaceListItemDto.AsDto(db.WorkspaceSites.IgnoreQueryFilters()), query.Page, query.PageSize, ct);
        }
    }
}
