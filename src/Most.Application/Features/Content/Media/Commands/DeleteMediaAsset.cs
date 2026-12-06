using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Media.Commands;

/// <summary>Deletes an image and its files; while any content uses it → 409 <c>content.media_in_use</c>.</summary>
public static class DeleteMediaAsset
{
    public sealed record Command(Guid Id) : IRequest;

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var asset = await db.MediaAssets.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
                ?? throw new NotFoundException<MediaAsset>(command.Id);

            if (await db.ContentItems.AnyAsync(c => c.CoverImageId == asset.Id, ct))
            {
                throw new ConflictException(ContentErrors.MediaInUse);
            }

            db.MediaAssets.Remove(asset);
            await db.SaveChangesAsync(ct);

            // After the row: if this fails, unreferenced files remain, never a row without files.
            await storage.DeleteVariantsAsync(asset.BlobPath, asset.Variants().Select(v => v.Width), ct);
        }
    }
}
