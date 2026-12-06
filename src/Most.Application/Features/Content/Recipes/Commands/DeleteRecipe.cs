using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Commands;

/// <summary>Deletes a draft recipe (with its old-slug redirects); a published one is unpublished first.</summary>
public static class DeleteRecipe
{
    public sealed record Command(Guid Id) : IRequest;

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var recipe = await db.ContentItems
                .FirstOrDefaultAsync(c => c.Id == command.Id && c.Type == ContentType.Recipe, ct)
                ?? throw new NotFoundException<ContentItem>(command.Id);

            recipe.EnsureCanBeDeleted();
            db.ContentItems.Remove(recipe);
            await db.SaveContentChangesAsync(ct);
        }
    }
}
