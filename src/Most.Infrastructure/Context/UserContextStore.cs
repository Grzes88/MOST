using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Most.Application.Abstractions;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Context;

/// <summary>Loads <see cref="UserSnapshot"/> from the database and caches it for five minutes.</summary>
internal sealed class UserContextStore(MostDbContext db, IMemoryCache cache) : IUserContextCache
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<UserSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var key = CacheKey(userId);
        if (cache.TryGetValue(key, out UserSnapshot? cached))
        {
            return cached;
        }

        var snapshot = await ((IAppDbContext)db).Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSnapshot(u.Id, u.DisplayName, u.IsOperator, u.PreferredLanguage))
            .FirstOrDefaultAsync(cancellationToken);

        if (snapshot is not null)
        {
            cache.Set(key, snapshot, CacheDuration);
        }

        return snapshot;
    }

    public void Invalidate(Guid userId) => cache.Remove(CacheKey(userId));

    private static string CacheKey(Guid userId) => $"execution-context:user:{userId}";
}
