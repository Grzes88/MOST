using Most.Application.Features.Content.Media.Models;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Recipes.Models;

/// <param name="Status">Computed for <c>now</c>: a published recipe with a future date is scheduled.</param>
/// <param name="Thumbnail">The smallest variant of the cover (at most 400 px wide); empty without a cover.</param>
public sealed record RecipeListItemDto(
    Guid Id,
    string Title,
    string Slug,
    ContentPublicationState Status,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<string> Tags,
    DateTimeOffset? PublishedAt,
    DateTimeOffset UpdatedAt,
    MediaVariantDto? Thumbnail);
