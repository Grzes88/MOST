using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Delivery.Models;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Delivery.Queries;

/// <summary>
/// "You may also like": other visible recipes of the same category, newest first. The recipe itself must be
/// visible under its current slug (an old slug is a 404 here; the recipe route redirects it).
/// </summary>
public static class GetDeliveryRelatedRecipes
{
    public const int DefaultLimit = 3;
    public const int MaxLimit = 12;

    public sealed record Query(string Slug, int Limit = DefaultLimit) : IRequest<IReadOnlyList<DeliveryRecipeListItemDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Limit)
                .InclusiveBetween(1, MaxLimit).WithErrorCode(ContentErrors.RelatedLimitInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage, TimeProvider time)
        : IRequestHandler<Query, IReadOnlyList<DeliveryRecipeListItemDto>>
    {
        public async Task<IReadOnlyList<DeliveryRecipeListItemDto>> Handle(Query query, CancellationToken ct)
        {
            var slug = query.Slug.Trim().ToLowerInvariant();
            var visible = db.ContentItems.AsNoTracking().Where(DeliveryVisibility.RecipesAt(time.GetUtcNow()));

            var current = await visible
                .Where(c => c.Slug == slug)
                .Select(c => new { c.Id, c.CategoryId })
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException(ContentErrors.DeliveryNotFound, ResourceNames.ContentItem, slug);

            if (current.CategoryId is null)
            {
                return [];
            }

            return await visible
                .Where(c => c.CategoryId == current.CategoryId && c.Id != current.Id)
                .OrderByDescending(c => c.PublishedAt)
                .ThenByDescending(c => c.Id)
                .Take(query.Limit)
                .Select(DeliveryRecipeListItemDto.AsDto(db.ContentCategories, storage.PublicBaseUrl))
                .ToListAsync(ct);
        }
    }
}
