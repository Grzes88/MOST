using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Errors;

namespace Most.Application.Features.Identity.Account.Commands;

public static class UpdatePreferences
{
    /// <param name="PreferredLanguage">A supported language, or <c>null</c> to follow the browser.</param>
    public sealed record Command(string? PreferredLanguage) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator(ISupportedLanguages languages)
        {
            RuleFor(x => x.PreferredLanguage)
                .Must(language => language is null || languages.IsSupported(language))
                .WithErrorCode(IdentityErrors.PreferredLanguageInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, IUserContextCache cache)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var user = await db.Users.FirstAsync(u => u.Id == context.Actor.Id, ct);

            user.ChangePreferredLanguage(command.PreferredLanguage);
            await db.SaveChangesAsync(ct);

            cache.Invalidate(user.Id);
        }
    }
}
