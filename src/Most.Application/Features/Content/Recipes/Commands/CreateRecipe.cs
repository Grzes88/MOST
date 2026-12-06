using FluentValidation;
using MediatR;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Recipes.Commands;

/// <summary>Creates a draft recipe from a title; the slug comes from the title (<c>-2</c>, <c>-3</c>… when taken).</summary>
public static class CreateRecipe
{
    public sealed record Command(string Title) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Title)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(ContentErrors.TitleRequired)
                .Length(ContentItem.TitleMinLength, ContentItem.TitleMaxLength).WithErrorCode(ContentErrors.TitleLength);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time)
        : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            var title = ContentItem.ValidTitle(command.Title);
            var slug = await ContentSlugs.UniqueContentSlugAsync(
                db,
                ContentType.Recipe,
                ContentSlug.FromTitle(title, ContentItem.SlugMaxLength, ContentItem.RecipeSlugFallback),
                ct);

            var recipe = ContentItem.CreateRecipe(context.Workspace.Id, context.Actor.Id, title, slug, time.GetUtcNow());
            db.ContentItems.Add(recipe);
            await db.SaveChangesAsync(ct);

            return recipe.Id;
        }
    }
}
