using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Content.Media.Models;
using Most.Core.Entities.Content;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Media.Queries;

/// <summary>An image with the URLs of its variants.</summary>
public static class GetMediaAsset
{
    public sealed record Query(Guid Id) : IRequest<MediaAssetDto>;

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage) : IRequestHandler<Query, MediaAssetDto>
    {
        public async Task<MediaAssetDto> Handle(Query query, CancellationToken ct)
            => await db.MediaAssets
                   .AsNoTracking()
                   .Where(m => m.Id == query.Id)
                   .Select(MediaAssetDto.AsDto(storage.PublicBaseUrl))
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<MediaAsset>(query.Id);
    }
}
