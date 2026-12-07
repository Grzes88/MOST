using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Delivery.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Delivery.Queries;

/// <summary>
/// A visible recipe by its slug. An old slug of a visible recipe leads to its current slug (the API answers 301).
/// A draft, a scheduled recipe and an unknown slug are the same 404 (<see cref="ContentErrors.DeliveryNotFound"/>).
/// </summary>
public static class GetDeliveryRecipe
{
    public sealed record Query(string Slug) : IRequest<DeliveryRecipeLookup>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, IMediaStorage storage, TimeProvider time)
        : IRequestHandler<Query, DeliveryRecipeLookup>
    {
        public async Task<DeliveryRecipeLookup> Handle(Query query, CancellationToken ct)
        {
            var slug = query.Slug.Trim().ToLowerInvariant();
            var visible = db.ContentItems.AsNoTracking().Where(DeliveryVisibility.RecipesAt(time.GetUtcNow()));

            var language = await db.Workspaces
                .AsNoTracking()
                .Where(w => w.Id == context.Workspace.Id)
                .Select(w => w.DefaultLanguage)
                .FirstAsync(ct);

            var recipe = await visible
                .Where(c => c.Slug == slug)
                .Select(DeliveryRecipeDto.AsDto(db.ContentCategories, storage.PublicBaseUrl, language))
                .FirstOrDefaultAsync(ct);
            if (recipe is not null)
            {
                return DeliveryRecipeLookup.Found(recipe);
            }

            var current = await db.ContentSlugRedirects
                .AsNoTracking()
                .Where(r => r.Type == ContentType.Recipe && r.OldSlug == slug)
                .Join(visible, r => r.ContentItemId, c => c.Id, (_, c) => c.Slug)
                .FirstOrDefaultAsync(ct);

            return current is not null
                ? DeliveryRecipeLookup.Moved(current)
                : throw new NotFoundException(ContentErrors.DeliveryNotFound, ResourceNames.ContentItem, slug);
        }
    }
}
