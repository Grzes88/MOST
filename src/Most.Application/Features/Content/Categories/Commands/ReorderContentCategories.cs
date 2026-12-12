using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Categories.Commands;

/// <summary>Sets the order of a type's categories; <c>ids</c> lists every one of them exactly once.</summary>
public static class ReorderContentCategories
{
    public sealed record Command(ContentType Type, IReadOnlyList<Guid> Ids) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Type)
                .IsInEnum().WithErrorCode(ContentErrors.TypeInvalid);
            RuleFor(x => x.Ids)
                .Cascade(CascadeMode.Stop)
                .NotNull().WithErrorCode(ContentErrors.CategoryOrderInvalid)
                .Must(ids => ids.Distinct().Count() == ids.Count).WithErrorCode(ContentErrors.CategoryOrderInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ISiteRebuildTrigger rebuild)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var categories = await db.ContentCategories
                .Where(c => c.Type == command.Type)
                .ToDictionaryAsync(c => c.Id, ct);

            if (categories.Count != command.Ids.Count || !command.Ids.All(categories.ContainsKey))
            {
                throw new DomainException(ContentErrors.CategoryOrderInvalid);
            }

            for (var i = 0; i < command.Ids.Count; i++)
            {
                categories[command.Ids[i]].MoveTo(i);
            }

            await db.SaveChangesAsync(ct);
            await rebuild.RequestAsync(context.Workspace.Id, ct);
        }
    }
}
