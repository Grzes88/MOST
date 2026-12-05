using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Most.Application.Common;

public static class QueryableExtensions
{
    public const int MaxPageSize = 100;

    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> query,
        bool condition,
        Expression<Func<T, bool>> predicate)
        => condition ? query.Where(predicate) : query;

    /// <summary>
    /// Pages an ordered query and projects only the requested page.
    /// Requiring <see cref="IOrderedQueryable{T}"/> makes paging without a sort order a compile error.
    /// </summary>
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<TSource, TResult>(
        this IOrderedQueryable<TSource> query,
        Expression<Func<TSource, TResult>> projection,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<TResult>(items, page, pageSize, totalCount);
    }
}
