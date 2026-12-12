using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Categories.Commands;

/// <summary>Deletes a category without content; with content → 409 <c>content.category_in_use</c>.</summary>
public static class DeleteContentCategory
{
    public sealed record Command(Guid Id) : IRequest;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var category = await db.ContentCategories.FirstOrDefaultAsync(c => c.Id == command.Id, ct)
                ?? throw new NotFoundException<ContentCategory>(command.Id);

            if (await db.ContentItems.AnyAsync(c => c.CategoryId == category.Id, ct))
            {
                throw new ConflictException(ContentErrors.CategoryInUse);
            }

            db.ContentCategories.Remove(category);
            await db.SaveChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);
        }
    }
}
