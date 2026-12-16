namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>An old slug of a visible item and its current slug; the front turns it into a 301 rule.</summary>
public sealed record DeliverySlugRedirectDto(string From, string To);
