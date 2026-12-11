using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content;

/// <summary>
/// Slug lookups within the current workspace (the workspace filter applies). A content slug must be free among
/// the current slugs and the redirected old slugs of other content of the same type.
/// </summary>
internal static class ContentSlugs
{
    // Room for a "-NN" suffix: a shortened base is still found by the prefix search.
    private const int SuffixRoom = 5;

    public static async Task<string> UniqueContentSlugAsync(IAppDbContext db, ContentType type, string slug, CancellationToken ct)
    {
        var prefix = Prefix(slug, ContentItem.SlugMaxLength);
        var taken = await db.ContentItems
            .Where(c => c.Type == type && c.Slug.StartsWith(prefix))
            .Select(c => c.Slug)
            .Union(db.ContentSlugRedirects
                .Where(r => r.Type == type && r.OldSlug.StartsWith(prefix))
                .Select(r => r.OldSlug))
            .ToListAsync(ct);

        return ContentSlug.MakeUnique(slug, ContentItem.SlugMaxLength, taken.Concat(ContentItem.ReservedSlugs).ToHashSet());
    }

    /// <summary>Whether another content item uses <paramref name="slug"/> now or redirects from it.</summary>
    public static async Task<bool> IsContentSlugTakenAsync(
        IAppDbContext db,
        ContentType type,
        string slug,
        Guid contentItemId,
        CancellationToken ct)
        => await db.ContentItems.AnyAsync(c => c.Type == type && c.Slug == slug && c.Id != contentItemId, ct)
           || await db.ContentSlugRedirects.AnyAsync(
               r => r.Type == type && r.OldSlug == slug && r.ContentItemId != contentItemId,
               ct);

    public static async Task<string> UniqueCategorySlugAsync(IAppDbContext db, ContentType type, string slug, CancellationToken ct)
    {
        var prefix = Prefix(slug, ContentCategory.SlugMaxLength);
        var taken = await db.ContentCategories
            .Where(c => c.Type == type && c.Slug.StartsWith(prefix))
            .Select(c => c.Slug)
            .ToListAsync(ct);

        return ContentSlug.MakeUnique(slug, ContentCategory.SlugMaxLength, taken.ToHashSet());
    }

    private static string Prefix(string slug, int maxLength)
        => slug.Length > maxLength - SuffixRoom ? slug[..(maxLength - SuffixRoom)] : slug;
}
