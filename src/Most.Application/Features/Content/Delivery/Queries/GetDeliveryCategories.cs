using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Content.Delivery.Models;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Delivery.Queries;

/// <summary>Categories of one content type in the workspace's order, each with the number of recipes visible now.</summary>
public static class GetDeliveryCategories
{
    public sealed record Query(ContentType Type = ContentType.Recipe, int Page = 1, int PageSize = QueryableExtensions.MaxPageSize)
        : IRequest<PagedResult<DeliveryCategoryDto>>;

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

    internal sealed class Handler(IAppDbContext db, TimeProvider time)
        : IRequestHandler<Query, PagedResult<DeliveryCategoryDto>>
    {
        public Task<PagedResult<DeliveryCategoryDto>> Handle(Query query, CancellationToken ct)
        {
            var now = time.GetUtcNow();

            return db.ContentCategories
                .AsNoTracking()
                .Where(c => c.Type == query.Type)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.Name)
                .ThenBy(c => c.Id)
                .ToPagedResultAsync(
                    c => new DeliveryCategoryDto(
                        c.Name,
                        c.Slug,
                        db.ContentItems.Count(i => i.CategoryId == c.Id
                            && i.Type == query.Type
                            && i.Status == ContentStatus.Published
                            && i.PublishedAt <= now)),
                    query.Page,
                    query.PageSize,
                    ct);
        }
    }
}
