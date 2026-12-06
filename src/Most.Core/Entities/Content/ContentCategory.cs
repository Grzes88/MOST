using Most.Core.Common;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>A category of one content type in a workspace (e.g. Soups, Desserts), in the workspace's own order.</summary>
public sealed class ContentCategory : IWorkspaceOwned
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 60;
    public const int SlugMaxLength = 60;

    /// <summary>Used as the slug when nothing of the name is left after transliteration.</summary>
    public const string SlugFallback = "category";

    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public ContentType Type { get; private set; }
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public int SortOrder { get; private set; }

    private ContentCategory() { } // EF Core

    /// <param name="slug">A free slug, see <see cref="ContentSlug"/>.</param>
    public static ContentCategory Create(Guid workspaceId, ContentType type, string name, string slug, int sortOrder)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainException(ContentErrors.TypeInvalid);
        }

        var category = new ContentCategory
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            Type = type,
            SortOrder = sortOrder
        };
        category.Rename(name, slug);

        return category;
    }

    /// <param name="slug">A free slug; the caller checks uniqueness.</param>
    public void Rename(string name, string slug)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException(ContentErrors.CategoryNameRequired);
        }

        if (trimmed.Length is < NameMinLength or > NameMaxLength)
        {
            throw new DomainException(ContentErrors.CategoryNameLength, new { MinLength = NameMinLength, MaxLength = NameMaxLength });
        }

        var normalized = ContentSlug.Normalize(slug);
        if (!ContentSlug.IsValid(normalized, SlugMaxLength))
        {
            throw new DomainException(ContentErrors.SlugInvalid, new { MaxLength = SlugMaxLength });
        }

        Name = trimmed;
        Slug = normalized;
    }

    public void MoveTo(int sortOrder) => SortOrder = sortOrder;
}
