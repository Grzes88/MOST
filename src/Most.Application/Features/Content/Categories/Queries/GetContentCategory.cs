using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Categories.Models;
using Most.Core.Entities.Content;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Categories.Queries;

public static class GetContentCategory
{
    public sealed record Query(Guid Id) : IRequest<ContentCategoryDto>;

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, ContentCategoryDto>
    {
        public async Task<ContentCategoryDto> Handle(Query query, CancellationToken ct)
            => await db.ContentCategories
                   .AsNoTracking()
                   .Where(c => c.Id == query.Id)
                   .Select(ContentCategoryDto.AsDto)
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<ContentCategory>(query.Id);
    }
}
