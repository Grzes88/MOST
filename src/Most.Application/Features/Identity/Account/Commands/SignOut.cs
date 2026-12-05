using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Common;

namespace Most.Application.Features.Identity.Account.Commands;

public static class SignOut
{
    public sealed record Command(string? RefreshToken) : IRequest;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, ITokenService tokens, TimeProvider time)
        : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            if (command.RefreshToken.IsNotSet())
            {
                return;
            }

            var hash = tokens.HashRefreshToken(command.RefreshToken);
            var stored = await db.RefreshTokens
                .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UserId == context.Actor.Id, ct);

            if (stored is null)
            {
                return;
            }

            stored.Revoke(time.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
    }
}
