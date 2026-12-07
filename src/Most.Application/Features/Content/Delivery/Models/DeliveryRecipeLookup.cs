namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>What a recipe address leads to: the recipe, or (old slug) the current slug to redirect to.</summary>
public sealed record DeliveryRecipeLookup(DeliveryRecipeDto? Recipe, string? RedirectTo)
{
    public static DeliveryRecipeLookup Found(DeliveryRecipeDto recipe) => new(recipe, null);

    public static DeliveryRecipeLookup Moved(string slug) => new(null, slug);
}
