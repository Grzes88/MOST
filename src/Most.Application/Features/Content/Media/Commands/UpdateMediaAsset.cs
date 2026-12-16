using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Media.Commands;

/// <summary>Changes the alternative text of an image (empty removes it).</summary>
public static class UpdateMediaAsset
{
    /// <param name="Id">Set from the route by the controller; a value in the body is ignored.</param>
    public sealed record Command(Guid Id, string? AltText) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.AltText)
                .MaximumLength(MediaAsset.AltTextMaxLength).WithErrorCode(ContentErrors.MediaAltTextTooLong);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var asset = await db.MediaAssets.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
                ?? throw new NotFoundException<MediaAsset>(command.Id);

            asset.ChangeAltText(command.AltText);
            await db.SaveChangesAsync(ct);

            // The alternative text is on the blog when the image is the cover of a published or scheduled recipe.
            if (await db.ContentItems.AnyAsync(c => c.CoverImageId == asset.Id && c.Status == ContentStatus.Published, ct))
            {
                await rebuild.RequestAsync(context.Workspace.Id, ct);
            }
        }
    }
}
