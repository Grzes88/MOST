using System.Linq.Expressions;
using Most.Application.Features.Content.Media.Models;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Recipes.Models;

/// <param name="Status">Computed for <c>now</c>: a published recipe with a future date is scheduled.</param>
/// <param name="CoverImage">The cover with the URLs of its variants; empty when there is none.</param>
/// <param name="Version">Send it back with <c>PUT</c>; a stale one is a 409 <c>content.concurrency_conflict</c>.</param>
public sealed record RecipeDto(
    Guid Id,
    string Title,
    string Slug,
    string? Summary,
    Guid? CategoryId,
    IReadOnlyList<string> Tags,
    ContentPublicationState Status,
    DateTimeOffset? PublishedAt,
    string? SeoTitle,
    string? SeoDescription,
    MediaAssetDto? CoverImage,
    RecipeDetailsDto Recipe,
    DateTimeOffset CreatedAt,
    Guid CreatedBy,
    DateTimeOffset UpdatedAt,
    Guid UpdatedBy,
    uint Version)
{
    /// <param name="publicMediaUrl"><c>IMediaStorage.PublicBaseUrl</c>; image URLs are built after the query.</param>
    public static Expression<Func<ContentItem, RecipeDto>> AsDto(DateTimeOffset now, string publicMediaUrl) =>
        c => new RecipeDto(
            c.Id,
            c.Title,
            c.Slug,
            c.Summary,
            c.CategoryId,
            c.Tags,
            c.Status == ContentStatus.Draft
                ? ContentPublicationState.Draft
                : c.PublishedAt > now ? ContentPublicationState.Scheduled : ContentPublicationState.Published,
            c.PublishedAt,
            c.SeoTitle,
            c.SeoDescription,
            c.CoverImage == null
                ? null
                : new MediaAssetDto(
                    c.CoverImage.Id,
                    c.CoverImage.ContentType,
                    c.CoverImage.Width,
                    c.CoverImage.Height,
                    c.CoverImage.SizeBytes,
                    c.CoverImage.AltText,
                    MediaVariantDto.For(publicMediaUrl, c.CoverImage.BlobPath, c.CoverImage.Width, c.CoverImage.Height),
                    c.CoverImage.CreatedAt),
            new RecipeDetailsDto(
                c.Recipe!.Servings,
                c.Recipe.PrepMinutes,
                c.Recipe.CookMinutes,
                c.Recipe.Difficulty,
                c.Recipe.Tip,
                c.Recipe.Ingredients
                    .Select(i => new RecipeIngredientDto(i.Key, i.Quantity, i.Unit, i.Name, i.Note, i.Group))
                    .ToList(),
                c.Recipe.Steps
                    .Select(s => new RecipeStepDto(s.Text, s.TimerSeconds, s.TimerLabel, s.IngredientKeys))
                    .ToList()),
            c.CreatedAt,
            c.CreatedBy,
            c.UpdatedAt,
            c.UpdatedBy,
            c.Version);
}
