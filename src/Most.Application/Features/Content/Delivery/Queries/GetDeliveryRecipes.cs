using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Content.Delivery.Models;
using Most.Core.Common;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Delivery.Queries;

/// <summary>Visible recipes of the workspace from the address, newest first; optionally of one category or tag.</summary>
public static class GetDeliveryRecipes
{
    /// <param name="Category">A category slug; an unknown one gives an empty list.</param>
    /// <param name="Tag">An exact tag.</param>
    public sealed record Query(string? Category, string? Tag, int Page = 1, int PageSize = 20)
        : IRequest<PagedResult<DeliveryRecipeListItemDto>>;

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

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage, TimeProvider time)
        : IRequestHandler<Query, PagedResult<DeliveryRecipeListItemDto>>
    {
        public Task<PagedResult<DeliveryRecipeListItemDto>> Handle(Query query, CancellationToken ct)
        {
            var category = query.Category.IsSet() ? query.Category.Trim().ToLowerInvariant() : null;
            var tag = query.Tag.IsSet() ? query.Tag.Trim().ToLowerInvariant() : null;

            return db.ContentItems
                .AsNoTracking()
                .Where(DeliveryVisibility.RecipesAt(time.GetUtcNow()))
                .WhereIf(
                    category is not null,
                    c => db.ContentCategories.Any(k => k.Id == c.CategoryId && k.Type == ContentType.Recipe && k.Slug == category))
                .WhereIf(tag is not null, c => c.Tags.Contains(tag!))
                .OrderByDescending(c => c.PublishedAt)
                .ThenByDescending(c => c.Id)
                .ToPagedResultAsync(
                    DeliveryRecipeListItemDto.AsDto(db.ContentCategories, storage.PublicBaseUrl),
                    query.Page,
                    query.PageSize,
                    ct);
        }
    }
}
