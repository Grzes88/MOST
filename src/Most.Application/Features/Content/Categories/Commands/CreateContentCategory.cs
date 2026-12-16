using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Categories.Commands;

/// <summary>Adds a category at the end of the type's list; the slug comes from the name.</summary>
public static class CreateContentCategory
{
    public sealed record Command(ContentType Type, string Name) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Type)
                .IsInEnum().WithErrorCode(ContentErrors.TypeInvalid);
            RuleFor(x => x.Name)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(ContentErrors.CategoryNameRequired)
                .Length(ContentCategory.NameMinLength, ContentCategory.NameMaxLength).WithErrorCode(ContentErrors.CategoryNameLength);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            var slug = await ContentSlugs.UniqueCategorySlugAsync(
                db,
                command.Type,
                ContentSlug.FromTitle(command.Name.Trim(), ContentCategory.SlugMaxLength, ContentCategory.SlugFallback),
                ct);
            var last = await db.ContentCategories
                .Where(c => c.Type == command.Type)
                .MaxAsync(c => (int?)c.SortOrder, ct);

            var category = ContentCategory.Create(context.Workspace.Id, command.Type, command.Name, slug, (last ?? -1) + 1);
            db.ContentCategories.Add(category);
            await db.SaveChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);

            return category.Id;
        }
    }
}
