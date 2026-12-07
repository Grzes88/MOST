using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Content.Media.Models;
using Most.Application.Features.Content.Recipes.Models;
using Most.Core.Common;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Recipes.Queries;

/// <summary>Recipes of the current workspace; by default the most recently changed first.</summary>
public static class GetRecipes
{
    public const string DefaultSort = "-updatedAt";

    /// <summary>A field name, with <c>-</c> in front for descending order.</summary>
    public static readonly IReadOnlySet<string> Sorts = new HashSet<string>(StringComparer.Ordinal)
    {
        "updatedAt", "-updatedAt", "title", "-title", "publishedAt", "-publishedAt", "createdAt", "-createdAt"
    };

    /// <param name="Status">Draft, scheduled (published with a future date) or published (visible now).</param>
    public sealed record Query(
        ContentPublicationState? Status,
        Guid? CategoryId,
        string? Tag,
        string? Search,
        int Page = 1,
        int PageSize = 20,
        string? Sort = DefaultSort) : IRequest<PagedResult<RecipeListItemDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Page)
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, QueryableExtensions.MaxPageSize).WithErrorCode(CommonErrors.PageSizeInvalid);
            RuleFor(x => x.Sort)
                .Must(s => s.IsNotSet() || Sorts.Contains(s)).WithErrorCode(ContentErrors.SortInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, IMediaStorage storage, TimeProvider time)
        : IRequestHandler<Query, PagedResult<RecipeListItemDto>>
    {
        public Task<PagedResult<RecipeListItemDto>> Handle(Query query, CancellationToken ct)
        {
            var now = time.GetUtcNow();
            var mediaUrl = storage.PublicBaseUrl;
            var search = query.Search.IsSet() ? query.Search.Trim().ToLowerInvariant() : null;
            var tag = query.Tag.IsSet() ? query.Tag.Trim().ToLowerInvariant() : null;

            var recipes = db.ContentItems
                .AsNoTracking()
                .Where(c => c.Type == ContentType.Recipe)
                .WhereIf(query.Status == ContentPublicationState.Draft, c => c.Status == ContentStatus.Draft)
                .WhereIf(
                    query.Status == ContentPublicationState.Scheduled,
                    c => c.Status == ContentStatus.Published && c.PublishedAt > now)
                .WhereIf(
                    query.Status == ContentPublicationState.Published,
                    c => c.Status == ContentStatus.Published && c.PublishedAt <= now)
                .WhereIf(query.CategoryId is not null, c => c.CategoryId == query.CategoryId)
                .WhereIf(tag is not null, c => c.Tags.Contains(tag!))
                .WhereIf(search is not null, c => c.Title.ToLower().Contains(search!));

            var rows =
                from c in recipes
                join category in db.ContentCategories on c.CategoryId equals category.Id into categories
                from category in categories.DefaultIfEmpty()
                select new { Item = c, CategoryName = category != null ? category.Name : null };

            var sorted = (query.Sort.IsSet() ? query.Sort : DefaultSort) switch
            {
                "updatedAt" => rows.OrderBy(r => r.Item.UpdatedAt),
                "title" => rows.OrderBy(r => r.Item.Title),
                "-title" => rows.OrderByDescending(r => r.Item.Title),
                "publishedAt" => rows.OrderBy(r => r.Item.PublishedAt),
                "-publishedAt" => rows.OrderByDescending(r => r.Item.PublishedAt),
                "createdAt" => rows.OrderBy(r => r.Item.CreatedAt),
                "-createdAt" => rows.OrderByDescending(r => r.Item.CreatedAt),
                _ => rows.OrderByDescending(r => r.Item.UpdatedAt)
            };

            return sorted
                .ThenBy(r => r.Item.Id)
                .ToPagedResultAsync(
                    r => new RecipeListItemDto(
                        r.Item.Id,
                        r.Item.Title,
                        r.Item.Slug,
                        r.Item.Status == ContentStatus.Draft
                            ? ContentPublicationState.Draft
                            : r.Item.PublishedAt > now ? ContentPublicationState.Scheduled : ContentPublicationState.Published,
                        r.Item.CategoryId,
                        r.CategoryName,
                        r.Item.Tags,
                        r.Item.PublishedAt,
                        r.Item.UpdatedAt,
                        r.Item.CoverImage == null
                            ? null
                            : MediaVariantDto.Thumbnail(mediaUrl, r.Item.CoverImage.BlobPath, r.Item.CoverImage.Width, r.Item.CoverImage.Height)),
                    query.Page,
                    query.PageSize,
                    ct);
        }
    }
}
