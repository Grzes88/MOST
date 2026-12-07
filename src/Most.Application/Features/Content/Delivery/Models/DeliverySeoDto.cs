using Most.Core.Common;

namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>Title and description for the page head; the recipe's title and summary when the SEO fields are empty.</summary>
public sealed record DeliverySeoDto(string Title, string? Description)
{
    public static DeliverySeoDto From(string? seoTitle, string? seoDescription, string title, string? summary)
        => new(seoTitle.IsSet() ? seoTitle : title, seoDescription.IsSet() ? seoDescription : summary);
}
