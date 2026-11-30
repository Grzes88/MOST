using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Common;
using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Identity.Account.Commands;

/// <summary>
/// Exchanges a refresh token for a new access token and a new refresh token (rotation).
/// Named RefreshSession so it does not clash with the RefreshToken entity.
/// </summary>
public static class RefreshSession
{
    public sealed record Command(string? RefreshToken) : IRequest<AuthSession>;

    internal sealed class Handler(IAppDbContext db, ITokenService tokens, TimeProvider time)
        : IRequestHandler<Command, AuthSession>
    {
        public async Task<AuthSession> Handle(Command command, CancellationToken ct)
        {
            if (command.RefreshToken.IsNotSet())
            {
                throw new UnauthorizedException(IdentityErrors.RefreshTokenInvalid);
            }

            var now = time.GetUtcNow();
            var hash = tokens.HashRefreshToken(command.RefreshToken);
            var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                ?? throw new UnauthorizedException(IdentityErrors.RefreshTokenInvalid);

            if (stored.IsRevoked)
            {
                // Just rotated (e.g. two tabs refreshing at once): reject this request only;
                // the other tab already holds the successor and keeps the session.
                if (!stored.WasRotatedWithin(now, tokens.RefreshTokenReuseGracePeriod))
                {
                    // Reused later, or revoked without a successor: it leaked, so end every session of this user.
                    await RevokeAllAsync(stored.UserId, now, ct);
                }

                throw new UnauthorizedException(IdentityErrors.RefreshTokenInvalid);
            }

            if (!stored.IsActive(now))
            {
                throw new UnauthorizedException(IdentityErrors.RefreshTokenInvalid);
            }

            var user = await db.Users.FirstAsync(u => u.Id == stored.UserId, ct);
            var next = tokens.CreateRefreshToken();

            stored.Revoke(now, next.Hash);
            db.RefreshTokens.Add(RefreshToken.Create(user.Id, next.Hash, now, tokens.RefreshTokenLifetime));

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request rotated the same token in the meantime (row version changed): that one wins.
                throw new UnauthorizedException(IdentityErrors.RefreshTokenInvalid);
            }

            return new AuthSession(tokens.CreateAccessToken(user), next);
        }

        private async Task RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
        {
            var active = await db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var token in active)
            {
                token.Revoke(now);
            }

            await db.SaveChangesAsync(ct);
        }
    }
}
