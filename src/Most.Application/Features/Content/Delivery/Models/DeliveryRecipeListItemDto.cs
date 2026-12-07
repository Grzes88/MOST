using System.Linq.Expressions;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>A recipe on a list (newest, category, related): enough for a card and a link.</summary>
public sealed record DeliveryRecipeListItemDto(
    string Slug,
    string Title,
    string? Summary,
    DeliveryImageDto? Image,
    DeliveryCategoryRefDto? Category,
    IReadOnlyList<string> Tags,
    int? Servings,
    Difficulty? Difficulty,
    DeliveryTimesDto Times,
    DateTimeOffset PublishedAt,
    DateTimeOffset UpdatedAt)
{
    /// <param name="categories">The workspace's categories (filtered query); the recipe's one is looked up in it.</param>
    /// <param name="publicMediaUrl"><c>IMediaStorage.PublicBaseUrl</c>; image URLs are built after the query.</param>
    public static Expression<Func<ContentItem, DeliveryRecipeListItemDto>> AsDto(
        IQueryable<ContentCategory> categories,
        string publicMediaUrl) =>
        c => new DeliveryRecipeListItemDto(
            c.Slug,
            c.Title,
            c.Summary,
            c.CoverImage == null
                ? null
                : DeliveryImageDto.From(publicMediaUrl, c.CoverImage.BlobPath, c.CoverImage.Width, c.CoverImage.Height, c.CoverImage.AltText),
            categories
                .Where(category => category.Id == c.CategoryId)
                .Select(category => new DeliveryCategoryRefDto(category.Name, category.Slug))
                .FirstOrDefault(),
            c.Tags,
            c.Recipe!.Servings,
            c.Recipe.Difficulty,
            DeliveryTimesDto.From(c.Recipe.PrepMinutes, c.Recipe.CookMinutes),
            c.PublishedAt!.Value,
            c.UpdatedAt);
}
