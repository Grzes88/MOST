namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>Body of the 301 for an old slug: the recipe's current slug (the <c>Location</c> header has the full path).</summary>
public sealed record DeliveryRedirectDto(string RedirectTo);
