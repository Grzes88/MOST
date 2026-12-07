namespace Most.Application.Features.Content.Delivery.Models;

/// <param name="RecipeCount">Recipes visible now (published, publication time reached); 0 is listed too.</param>
public sealed record DeliveryCategoryDto(string Name, string Slug, int RecipeCount);
