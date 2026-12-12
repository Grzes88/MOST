using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Commands;

/// <summary>
/// Publishes a recipe now or schedules it (<c>publishAt</c> in the future). Refused with
/// <c>content.recipe_incomplete</c> and the missing fields while the recipe is not complete.
/// </summary>
public static class PublishRecipe
{
    /// <param name="Id">Set from the route by the controller; a value in the body is ignored.</param>
    /// <param name="PublishAt">Empty = now.</param>
    public sealed record Command(Guid Id, DateTimeOffset? PublishAt) : IRequest;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            // The cover is loaded: its alternative text is required for publication.
            var recipe = await db.ContentItems
                .Include(c => c.CoverImage)
                .FirstOrDefaultAsync(c => c.Id == command.Id && c.Type == ContentType.Recipe, ct)
                ?? throw new NotFoundException<ContentItem>(command.Id);

            recipe.Publish(command.PublishAt, context.Actor.Id, time.GetUtcNow());
            await db.SaveContentChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);
        }
    }
}
