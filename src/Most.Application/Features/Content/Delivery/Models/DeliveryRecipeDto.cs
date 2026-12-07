using System.Linq.Expressions;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>
/// A published recipe for fronts: what schema.org/Recipe needs (the front builds the JSON-LD) and the data for
/// cook mode. A stable public model (<c>docs/api/delivery.md</c>): no user ids, versions or other internal fields.
/// </summary>
/// <param name="Language">The workspace's language (<c>inLanguage</c>); <see cref="DeliveryIngredientDto.Text"/> is written in it.</param>
/// <param name="Servings">Base servings; ingredient quantities are for this many.</param>
public sealed record DeliveryRecipeDto(
    string Slug,
    string Title,
    string? Summary,
    string Language,
    DeliveryImageDto? Image,
    DeliveryCategoryRefDto? Category,
    IReadOnlyList<string> Tags,
    int? Servings,
    Difficulty? Difficulty,
    DeliveryTimesDto Times,
    IReadOnlyList<DeliveryIngredientDto> Ingredients,
    IReadOnlyList<DeliveryStepDto> Steps,
    string? Tip,
    DateTimeOffset PublishedAt,
    DateTimeOffset UpdatedAt,
    DeliverySeoDto Seo)
{
    /// <param name="categories">The workspace's categories (filtered query); the recipe's one is looked up in it.</param>
    /// <param name="publicMediaUrl"><c>IMediaStorage.PublicBaseUrl</c>; image URLs are built after the query.</param>
    /// <param name="language">The workspace's language; numbers in ingredient texts follow it.</param>
    public static Expression<Func<ContentItem, DeliveryRecipeDto>> AsDto(
        IQueryable<ContentCategory> categories,
        string publicMediaUrl,
        string language)
    {
        var culture = DeliveryFormat.Culture(language);
        return c => new DeliveryRecipeDto(
            c.Slug,
            c.Title,
            c.Summary,
            language,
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
            DeliveryIngredientDto.ListFrom(c.Recipe.Ingredients, culture),
            DeliveryStepDto.ListFrom(c.Recipe.Steps),
            c.Recipe.Tip,
            c.PublishedAt!.Value,
            c.UpdatedAt,
            DeliverySeoDto.From(c.SeoTitle, c.SeoDescription, c.Title, c.Summary));
    }
}
