using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Content;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Categories.Commands;

/// <summary>Renames a category; the slug changes only when one is given.</summary>
public static class UpdateContentCategory
{
    /// <param name="Id">Set from the route by the controller; a value in the body is ignored.</param>
    /// <param name="Slug">Empty = keep the current slug.</param>
    public sealed record Command(Guid Id, string Name, string? Slug) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(ContentErrors.CategoryNameRequired)
                .Length(ContentCategory.NameMinLength, ContentCategory.NameMaxLength).WithErrorCode(ContentErrors.CategoryNameLength);
            RuleFor(x => x.Slug)
                .Must(s => s.IsNotSet() || ContentSlug.IsValid(ContentSlug.Normalize(s), ContentCategory.SlugMaxLength))
                .WithErrorCode(ContentErrors.SlugInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var category = await db.ContentCategories.FirstOrDefaultAsync(c => c.Id == command.Id, ct)
                ?? throw new NotFoundException<ContentCategory>(command.Id);

            var slug = command.Slug.IsSet() ? ContentSlug.Normalize(command.Slug) : category.Slug;
            if (slug != category.Slug
                && await db.ContentCategories.AnyAsync(c => c.Type == category.Type && c.Slug == slug && c.Id != category.Id, ct))
            {
                throw new ConflictException(ContentErrors.SlugTaken);
            }

            category.Rename(command.Name, slug);
            await db.SaveChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);
        }
    }
}
