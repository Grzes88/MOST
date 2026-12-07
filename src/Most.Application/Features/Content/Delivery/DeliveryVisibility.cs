using System.Linq.Expressions;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Delivery;

/// <summary>What readers may see: published recipes whose publication time has come. Drafts and scheduled ones never.</summary>
internal static class DeliveryVisibility
{
    public static Expression<Func<ContentItem, bool>> RecipesAt(DateTimeOffset now)
        => c => c.Type == ContentType.Recipe && c.Status == ContentStatus.Published && c.PublishedAt <= now;
}
