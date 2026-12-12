using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes.Commands;

/// <summary>
/// Saves the whole recipe with the version it was read at. A published recipe also needs <c>Content.Publish</c>;
/// changing its slug keeps the old one as a redirect.
/// </summary>
public static class UpdateRecipe
{
    /// <param name="Id">Set from the route by the controller; a value in the body is ignored.</param>
    /// <param name="CoverImageId">An image of this workspace (<c>POST media</c>); empty removes the cover.</param>
    /// <param name="Version">The <c>version</c> from <c>GET</c>; stale → 409 <c>content.concurrency_conflict</c>.</param>
    public sealed record Command(
        Guid Id,
        uint Version,
        string Title,
        string Slug,
        string? Summary,
        Guid? CategoryId,
        IReadOnlyList<string>? Tags,
        string? SeoTitle,
        string? SeoDescription,
        RecipeDetailsData? Recipe,
        Guid? CoverImageId = null) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Title)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(ContentErrors.TitleRequired)
                .Length(ContentItem.TitleMinLength, ContentItem.TitleMaxLength).WithErrorCode(ContentErrors.TitleLength);
            RuleFor(x => x.Slug)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(ContentErrors.SlugRequired)
                .Must(s => ContentSlug.IsValid(ContentSlug.Normalize(s), ContentItem.SlugMaxLength)).WithErrorCode(ContentErrors.SlugInvalid);
            RuleFor(x => x.Summary)
                .MaximumLength(ContentItem.SummaryMaxLength).WithErrorCode(ContentErrors.SummaryTooLong);
            RuleFor(x => x.Tags)
                .Must(t => t is null || t.Count <= ContentItem.MaxTags).WithErrorCode(ContentErrors.TagsTooMany)
                .Must(t => t is null || t.All(tag => tag is not null && ContentItem.IsValidTag(tag.Trim()))).WithErrorCode(ContentErrors.TagInvalid)
                .Must(t => t is null || t.Select(tag => tag?.Trim()).Distinct().Count() == t.Count).WithErrorCode(ContentErrors.TagDuplicate);
            RuleFor(x => x.SeoTitle)
                .MaximumLength(ContentItem.SeoTitleMaxLength).WithErrorCode(ContentErrors.SeoTitleTooLong);
            RuleFor(x => x.SeoDescription)
                .MaximumLength(ContentItem.SeoDescriptionMaxLength).WithErrorCode(ContentErrors.SeoDescriptionTooLong);
            RuleFor(x => x.Recipe!)
                .SetValidator(new RecipeDetailsDataValidator())
                .When(x => x.Recipe is not null);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var recipe = await db.ContentItems
                .FirstOrDefaultAsync(c => c.Id == command.Id && c.Type == ContentType.Recipe, ct)
                ?? throw new NotFoundException<ContentItem>(command.Id);

            PublishedRecipeGuard.EnsureCanEdit(context, recipe);

            if (recipe.Version != command.Version)
            {
                throw new ConflictException(ContentErrors.ConcurrencyConflict);
            }

            if (command.CategoryId is { } categoryId
                && !await db.ContentCategories.AnyAsync(c => c.Id == categoryId && c.Type == ContentType.Recipe, ct))
            {
                throw new DomainException(ContentErrors.CategoryInvalid);
            }

            // The workspace filter applies: an image of another workspace is not found.
            var cover = command.CoverImageId is { } coverImageId
                ? await db.MediaAssets.FirstOrDefaultAsync(m => m.Id == coverImageId, ct)
                  ?? throw new DomainException(ContentErrors.CoverImageInvalid)
                : null;

            var now = time.GetUtcNow();
            var actorId = context.Actor.Id;
            var slug = ContentItem.ValidSlug(command.Slug);

            if (slug != recipe.Slug)
            {
                await ChangeSlugAsync(recipe, slug, actorId, now, ct);
            }

            recipe.UpdateRecipe(
                command.Title,
                command.Summary,
                command.CategoryId,
                command.Tags,
                command.SeoTitle,
                command.SeoDescription,
                command.Recipe ?? RecipeDetailsData.Empty,
                actorId,
                now);
            recipe.SetCover(cover, actorId, now);

            await db.SaveContentChangesAsync(ct);

            // Readers see published recipes (also scheduled ones, once their time comes); drafts do not concern the blog.
            if (recipe.Status == ContentStatus.Published)
            {
                await rebuild.RequestAsync(context.Workspace.Id, ct);
            }
        }

        private async Task ChangeSlugAsync(ContentItem recipe, string slug, Guid actorId, DateTimeOffset now, CancellationToken ct)
        {
            if (await ContentSlugs.IsContentSlugTakenAsync(db, recipe.Type, slug, recipe.Id, ct))
            {
                throw new ConflictException(ContentErrors.SlugTaken);
            }

            // Going back to one of its own old slugs: that slug is current again, not a redirect.
            var ownRedirects = await db.ContentSlugRedirects
                .Where(r => r.ContentItemId == recipe.Id && r.OldSlug == slug)
                .ToListAsync(ct);
            db.ContentSlugRedirects.RemoveRange(ownRedirects);

            if (recipe.ChangeSlug(slug, actorId, now) is { } redirect)
            {
                db.ContentSlugRedirects.Add(redirect);
            }
        }
    }
}
