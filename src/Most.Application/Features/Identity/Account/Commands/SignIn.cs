using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Identity.Account.Commands;

public static class SignIn
{
    public sealed record Command(string Email, string Password) : IRequest<AuthSession>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Email)
                .NotEmpty().WithErrorCode(IdentityErrors.EmailRequired);
            RuleFor(x => x.Password)
                .NotEmpty().WithErrorCode(IdentityErrors.PasswordRequired);
        }
    }

    internal sealed class Handler(
        IAppDbContext db,
        IIdentityService identity,
        ITokenService tokens,
        TimeProvider time) : IRequestHandler<Command, AuthSession>
    {
        public async Task<AuthSession> Handle(Command command, CancellationToken ct)
        {
            // Unknown e-mail, wrong password and locked account all end the same way.
            var userId = await identity.VerifyPasswordAsync(command.Email, command.Password, ct)
                ?? throw new UnauthorizedException(IdentityErrors.InvalidCredentials);

            var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
            var refreshToken = tokens.CreateRefreshToken();

            db.RefreshTokens.Add(RefreshToken.Create(user.Id, refreshToken.Hash, time.GetUtcNow(), tokens.RefreshTokenLifetime));
            await db.SaveChangesAsync(ct);

            return new AuthSession(tokens.CreateAccessToken(user), refreshToken);
        }
    }
}
