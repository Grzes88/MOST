using Most.Core.Common;
using Most.Core.Enums;

namespace Most.Core.Entities.Content;

/// <summary>
/// An old slug of published content that keeps pointing at it, so old links and search results still work.
/// Unique per workspace and content type; no other content may take the old slug.
/// </summary>
public sealed class ContentSlugRedirect : IWorkspaceOwned
{
    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public ContentType Type { get; private set; }
    public string OldSlug { get; private set; } = null!;
    public Guid ContentItemId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ContentSlugRedirect() { } // EF Core

    public static ContentSlugRedirect Create(Guid workspaceId, ContentType type, string oldSlug, Guid contentItemId, DateTimeOffset now)
        => new()
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            Type = type,
            OldSlug = oldSlug,
            ContentItemId = contentItemId,
            CreatedAt = now
        };
}
