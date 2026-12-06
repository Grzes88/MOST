using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Content.Categories.Models;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Categories.Queries;

/// <summary>Categories of one content type in the workspace's order.</summary>
public static class GetContentCategories
{
    public sealed record Query(ContentType Type = ContentType.Recipe, int Page = 1, int PageSize = QueryableExtensions.MaxPageSize)
        : IRequest<PagedResult<ContentCategoryDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Type)
                .IsInEnum().WithErrorCode(ContentErrors.TypeInvalid);
            RuleFor(x => x.Page)
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, QueryableExtensions.MaxPageSize).WithErrorCode(CommonErrors.PageSizeInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, PagedResult<ContentCategoryDto>>
    {
        public Task<PagedResult<ContentCategoryDto>> Handle(Query query, CancellationToken ct)
            => db.ContentCategories
                .AsNoTracking()
                .Where(c => c.Type == query.Type)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.Name)
                .ThenBy(c => c.Id)
                .ToPagedResultAsync(ContentCategoryDto.AsDto, query.Page, query.PageSize, ct);
    }
}
