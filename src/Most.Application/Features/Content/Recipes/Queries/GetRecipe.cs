using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Queries;

/// <summary>The whole recipe with its version, for editing.</summary>
public static class GetRecipe
{
    public sealed record Query(Guid Id) : IRequest<RecipeDto>;

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage, TimeProvider time) : IRequestHandler<Query, RecipeDto>
    {
        public async Task<RecipeDto> Handle(Query query, CancellationToken ct)
            => await db.ContentItems
                   .AsNoTracking()
                   .Where(c => c.Id == query.Id && c.Type == ContentType.Recipe)
                   .Select(RecipeDto.AsDto(time.GetUtcNow(), storage.PublicBaseUrl))
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<ContentItem>(query.Id);
    }
}
