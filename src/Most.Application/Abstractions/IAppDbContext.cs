using Microsoft.EntityFrameworkCore;
using Most.Core.Entities.Identity;

namespace Most.Application.Abstractions;

/// <summary>
/// Data access for handlers. Exposes entity sets and only the database operations handlers need,
/// never the whole <c>DatabaseFacade</c> (migrations, raw SQL and transactions stay in Infrastructure).
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    Task<bool> CanConnectAsync(CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
