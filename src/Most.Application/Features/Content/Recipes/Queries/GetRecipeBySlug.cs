using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Queries;

/// <summary>
/// The whole recipe for editing, found by its slug for the panel's address. An old slug of a published recipe
/// (a redirect) finds it too: the returned <see cref="RecipeDto.Slug"/> is the current one, so the panel can
/// replace the address.
/// </summary>
public static class GetRecipeBySlug
{
    public sealed record Query(string Slug) : IRequest<RecipeDto>;

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage, TimeProvider time) : IRequestHandler<Query, RecipeDto>
    {
        public async Task<RecipeDto> Handle(Query query, CancellationToken ct)
        {
            var slug = ContentSlug.Normalize(query.Slug);
            var id = await db.ContentItems
                         .AsNoTracking()
                         .Where(c => c.Type == ContentType.Recipe && c.Slug == slug)
                         .Select(c => (Guid?)c.Id)
                         .FirstOrDefaultAsync(ct)
                     ?? await db.ContentSlugRedirects
                         .AsNoTracking()
                         .Where(r => r.Type == ContentType.Recipe && r.OldSlug == slug)
                         .Select(r => (Guid?)r.ContentItemId)
                         .FirstOrDefaultAsync(ct)
                     ?? throw new NotFoundException<ContentItem>(slug);

            return await db.ContentItems
                       .AsNoTracking()
                       .Where(c => c.Id == id)
                       .Select(RecipeDto.AsDto(time.GetUtcNow(), storage.PublicBaseUrl))
                       .FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException<ContentItem>(slug);
        }
    }
}
