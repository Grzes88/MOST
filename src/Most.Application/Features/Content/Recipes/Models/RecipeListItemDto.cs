using Most.Core.Enums;

namespace Most.Application.Features.Content.Recipes.Models;

/// <param name="Status">Computed for <c>now</c>: a published recipe with a future date is scheduled.</param>
public sealed record RecipeListItemDto(
    Guid Id,
    string Title,
    string Slug,
    ContentPublicationState Status,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<string> Tags,
    DateTimeOffset? PublishedAt,
    DateTimeOffset UpdatedAt);
