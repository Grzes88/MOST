using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Operator.Users.Models;
using Most.Core.Common;
using Most.Core.Errors;

namespace Most.Application.Features.Operator.Users.Queries;

/// <summary>All accounts for the Operator Center, searched by e-mail or name (e.g. to pick a workspace owner).</summary>
public static class GetUsers
{
    public sealed record Query(string? Search, int Page = 1, int PageSize = 20) : IRequest<PagedResult<UserListItemDto>>;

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

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, PagedResult<UserListItemDto>>
    {
        public Task<PagedResult<UserListItemDto>> Handle(Query query, CancellationToken ct)
        {
            var term = query.Search.IsSet() ? query.Search.Trim().ToLowerInvariant() : null;

            return db.Users
                .AsNoTracking()
                .WhereIf(term is not null, u => u.Email.Contains(term!) || u.DisplayName.ToLower().Contains(term!))
                .OrderBy(u => u.DisplayName)
                .ThenBy(u => u.Id)
                .ToPagedResultAsync(UserListItemDto.AsDto, query.Page, query.PageSize, ct);
        }
    }
}
