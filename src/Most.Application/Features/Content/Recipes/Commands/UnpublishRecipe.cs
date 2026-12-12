using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Commands;

/// <summary>Takes a published or scheduled recipe back to a draft.</summary>
public static class UnpublishRecipe
{
    public sealed record Command(Guid Id) : IRequest;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var recipe = await db.ContentItems
                .FirstOrDefaultAsync(c => c.Id == command.Id && c.Type == ContentType.Recipe, ct)
                ?? throw new NotFoundException<ContentItem>(command.Id);

            recipe.Unpublish(context.Actor.Id, time.GetUtcNow());
            await db.SaveContentChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);
        }
    }
}
