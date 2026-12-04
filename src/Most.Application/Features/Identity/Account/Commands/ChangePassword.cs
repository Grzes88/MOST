using System.Text.Json.Serialization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Common;
using Most.Core.Entities.Identity;
using Most.Core.Errors;

namespace Most.Application.Features.Identity.Account.Commands;

/// <summary>
/// Changes the signed-in user's password and ends every other session: the active refresh tokens of the user are
/// deleted, except the one presented with this request, which is rotated, so the user stays signed in in this tab.
/// Access tokens already issued stay valid until they expire (60 min).
/// </summary>
public static class ChangePassword
{
    /// <param name="RefreshToken">From the refresh cookie (set by the controller, never read from the body).</param>
    public sealed record Command(string CurrentPassword, string NewPassword) : IRequest<AuthSession>
    {
        [JsonIgnore]
        public string? RefreshToken { get; init; }
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.CurrentPassword)
                .NotEmpty().WithErrorCode(IdentityErrors.CurrentPasswordRequired);

            RuleFor(x => x.NewPassword)
                .NotEmpty().WithErrorCode(IdentityErrors.PasswordRequired)
                .NotEqual(x => x.CurrentPassword, StringComparer.Ordinal).WithErrorCode(IdentityErrors.NewPasswordSameAsCurrent);
        }
    }

    internal sealed class Handler(
        IAppDbContext db,
        IIdentityService identity,
        IExecutionContext context,
        ITokenService tokens,
        TimeProvider time) : IRequestHandler<Command, AuthSession>
    {
        public async Task<AuthSession> Handle(Command command, CancellationToken ct)
        {
            var userId = context.Actor.Id;

            await identity.ChangePasswordAsync(userId, command.CurrentPassword, command.NewPassword, ct);

            var now = time.GetUtcNow();
            var currentHash = command.RefreshToken.IsSet() ? tokens.HashRefreshToken(command.RefreshToken) : null;
            var next = tokens.CreateRefreshToken();

            var active = await db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync(ct);

            // The current token is rotated (successor recorded), so a parallel refresh in another tab of this browser
            // falls into the grace period. The other sessions' tokens are deleted, not revoked: a revoked token
            // presented again counts as stolen and would end every session, including this one, as soon as
            // another device of the user tries to refresh. A deleted one is simply unknown (401).
            foreach (var token in active)
            {
                if (token.TokenHash == currentHash)
                {
                    token.Revoke(now, next.Hash);
                }
                else
                {
                    db.RefreshTokens.Remove(token);
                }
            }

            var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
            db.RefreshTokens.Add(RefreshToken.Create(userId, next.Hash, now, tokens.RefreshTokenLifetime));
            await db.SaveChangesAsync(ct);

            return new AuthSession(tokens.CreateAccessToken(user), next);
        }
    }
}
