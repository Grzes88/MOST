using Most.Core.Common;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Content;

/// <summary>
/// What every piece of a workspace's content has in common: title, address, summary, status, dates, category,
/// tags and SEO. The type-specific part sits next to it (today only <see cref="Recipe"/>).
/// </summary>
public sealed class ContentItem : IWorkspaceOwned
{
    public const int TitleMinLength = 3;
    public const int TitleMaxLength = 120;
    public const int SlugMaxLength = 120;
    public const int SummaryMaxLength = 300;
    public const int MaxTags = 15;
    public const int TagMinLength = 2;
    public const int TagMaxLength = 40;
    public const int SeoTitleMaxLength = 70;
    public const int SeoDescriptionMaxLength = 160;

    /// <summary>Used as the slug when nothing of the title is left after transliteration.</summary>
    public const string RecipeSlugFallback = "recipe";

    /// <summary>
    /// Slugs content may not take: the panel's "new" page sits at the same place as content
    /// (<c>/{workspace}/przepisy/nowy</c>), and so do the blog's list pages (<c>/przepisy/strona/2</c>).
    /// A slug made from a title skips them (<c>nowy-2</c>, <c>strona-2</c>).
    /// </summary>
    public static readonly IReadOnlySet<string> ReservedSlugs = new HashSet<string>(StringComparer.Ordinal) { "nowy", "strona" };

    /// <summary>Field path of the cover image in the list of what is missing for publication.</summary>
    public const string CoverImageField = "recipe.coverImage";

    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public ContentType Type { get; private set; }
    public string Title { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string? Summary { get; private set; }
    public Guid? CategoryId { get; private set; }
    public IReadOnlyList<string> Tags { get; private set; } = [];
    public ContentStatus Status { get; private set; }

    /// <summary>When readers see it; in the future means scheduled. Set only while published.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>The cover image, an image of the same workspace.</summary>
    public Guid? CoverImageId { get; private set; }

    /// <summary>Loaded when the cover matters (publication: its alternative text is required).</summary>
    public MediaAsset? CoverImage { get; private set; }
    public string? SeoTitle { get; private set; }
    public string? SeoDescription { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid UpdatedBy { get; private set; }

    /// <summary>Row version for optimistic concurrency (PostgreSQL <c>xmin</c>), set by the database.</summary>
    public uint Version { get; private set; }

    /// <summary>The recipe part; set for <see cref="ContentType.Recipe"/>.</summary>
    public RecipeDetails? Recipe { get; private set; }

    private ContentItem() { } // EF Core

    /// <summary>A new draft recipe; everything but the title may stay empty until publication.</summary>
    /// <param name="slug">A free slug, see <see cref="ContentSlug"/>.</param>
    public static ContentItem CreateRecipe(Guid workspaceId, Guid actorId, string title, string slug, DateTimeOffset now)
    {
        if (ReservedSlugs.Contains(ContentSlug.Normalize(slug)))
        {
            throw new DomainException(ContentErrors.SlugReserved);
        }

        var item = new ContentItem
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            Type = ContentType.Recipe,
            Title = ValidTitle(title),
            Slug = ValidSlug(slug),
            Status = ContentStatus.Draft,
            Recipe = RecipeDetails.Empty(),
            CreatedAt = now,
            CreatedBy = actorId
        };
        item.Touch(actorId, now);

        return item;
    }

    public static string ValidTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException(ContentErrors.TitleRequired);
        }

        return trimmed.Length is >= TitleMinLength and <= TitleMaxLength
            ? trimmed
            : throw new DomainException(ContentErrors.TitleLength, new { MinLength = TitleMinLength, MaxLength = TitleMaxLength });
    }

    public static string ValidSlug(string? slug)
    {
        var normalized = ContentSlug.Normalize(slug);
        return ContentSlug.IsValid(normalized, SlugMaxLength)
            ? normalized
            : throw new DomainException(ContentErrors.SlugInvalid, new { MaxLength = SlugMaxLength });
    }

    /// <summary>Saves the whole recipe except the slug and publication (see <see cref="ChangeSlug"/>, <see cref="Publish"/>).</summary>
    public void UpdateRecipe(
        string title,
        string? summary,
        Guid? categoryId,
        IReadOnlyList<string>? tags,
        string? seoTitle,
        string? seoDescription,
        RecipeDetailsData recipe,
        Guid actorId,
        DateTimeOffset now)
    {
        EnsureType(ContentType.Recipe);

        Title = ValidTitle(title);
        Summary = RecipeIngredient.Optional(summary, SummaryMaxLength, ContentErrors.SummaryTooLong);
        CategoryId = categoryId;
        Tags = ValidTags(tags ?? []);
        SeoTitle = RecipeIngredient.Optional(seoTitle, SeoTitleMaxLength, ContentErrors.SeoTitleTooLong);
        SeoDescription = RecipeIngredient.Optional(seoDescription, SeoDescriptionMaxLength, ContentErrors.SeoDescriptionTooLong);
        Recipe = RecipeDetails.Create(recipe, Recipe);
        Touch(actorId, now);
    }

    /// <summary>Sets or removes (<c>null</c>) the cover image; it must be an image of the same workspace.</summary>
    public void SetCover(MediaAsset? cover, Guid actorId, DateTimeOffset now)
    {
        if (cover is not null && cover.WorkspaceId != WorkspaceId)
        {
            throw new DomainException(ContentErrors.CoverImageInvalid);
        }

        if (cover?.Id == CoverImageId)
        {
            CoverImage = cover;
            return;
        }

        CoverImageId = cover?.Id;
        CoverImage = cover;
        Touch(actorId, now);
    }

    /// <summary>
    /// Changes the slug; the caller has checked that it is free. For published content the old slug must keep
    /// working, so the redirect to store is returned.
    /// </summary>
    public ContentSlugRedirect? ChangeSlug(string slug, Guid actorId, DateTimeOffset now)
    {
        var normalized = ValidSlug(slug);
        if (normalized == Slug)
        {
            return null;
        }

        if (ReservedSlugs.Contains(normalized))
        {
            throw new DomainException(ContentErrors.SlugReserved);
        }

        var redirect = Status == ContentStatus.Published
            ? ContentSlugRedirect.Create(WorkspaceId, Type, Slug, Id, now)
            : null;

        Slug = normalized;
        Touch(actorId, now);

        return redirect;
    }

    /// <summary>
    /// Publishes now (<paramref name="publishAt"/> empty) or schedules for later. Refused while the content is
    /// incomplete (<see cref="ContentErrors.RecipeIncomplete"/> with what is missing per field).
    /// Publishing already published content again without a time keeps its publication time.
    /// </summary>
    public void Publish(DateTimeOffset? publishAt, Guid actorId, DateTimeOffset now)
    {
        if (publishAt < now)
        {
            throw new DomainException(ContentErrors.PublishAtInPast);
        }

        var missing = MissingForPublication()
            .GroupBy(m => m.Key, m => m.Value)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g]);
        if (missing.Count > 0)
        {
            throw new DomainException(ContentErrors.RecipeIncomplete, missing);
        }

        PublishedAt = publishAt ?? (StateAt(now) == ContentPublicationState.Published ? PublishedAt : now);
        Status = ContentStatus.Published;
        Touch(actorId, now);
    }

    /// <summary>Takes published or scheduled content back to a draft.</summary>
    public void Unpublish(Guid actorId, DateTimeOffset now)
    {
        Status = ContentStatus.Draft;
        PublishedAt = null;
        Touch(actorId, now);
    }

    /// <summary>Only drafts are deleted; published content is unpublished first.</summary>
    public void EnsureCanBeDeleted()
    {
        if (Status != ContentStatus.Draft)
        {
            throw new DomainException(ContentErrors.PublishedCannotBeDeleted);
        }
    }

    public ContentPublicationState StateAt(DateTimeOffset now)
        => Status == ContentStatus.Draft
            ? ContentPublicationState.Draft
            : PublishedAt > now ? ContentPublicationState.Scheduled : ContentPublicationState.Published;

    /// <summary>What is missing for publication: field path (camelCase) → message code. Empty when complete.</summary>
    public IEnumerable<KeyValuePair<string, string>> MissingForPublication()
    {
        if (Title.IsNotSet())
        {
            yield return new("title", ContentErrors.TitleRequired);
        }

        if (Slug.IsNotSet())
        {
            yield return new("slug", ContentErrors.SlugRequired);
        }

        if (Summary.IsNotSet())
        {
            yield return new("summary", ContentErrors.SummaryRequired);
        }

        if (CategoryId is null)
        {
            yield return new("categoryId", ContentErrors.CategoryRequired);
        }

        if (Type == ContentType.Recipe)
        {
            foreach (var missing in (Recipe ?? RecipeDetails.Empty()).MissingForPublication())
            {
                yield return missing;
            }

            if (MissingCover() is { } coverCode)
            {
                yield return new(CoverImageField, coverCode);
            }
        }
    }

    /// <summary>The cover with alternative text is required for publication (schema.org/Recipe image, accessibility).</summary>
    private string? MissingCover()
    {
        if (CoverImageId is null)
        {
            return ContentErrors.CoverImageRequired;
        }

        var cover = CoverImage ?? throw new InvalidOperationException("Load the cover image before checking publication.");
        return cover.AltText.IsNotSet() ? ContentErrors.CoverImageAltTextRequired : null;
    }

    private static string[] ValidTags(IReadOnlyList<string> tags)
    {
        if (tags.Count > MaxTags)
        {
            throw new DomainException(ContentErrors.TagsTooMany, new { Max = MaxTags });
        }

        var result = new List<string>(tags.Count);
        foreach (var tag in tags)
        {
            var trimmed = tag?.Trim() ?? string.Empty;
            if (!IsValidTag(trimmed))
            {
                throw new DomainException(ContentErrors.TagInvalid, new { MinLength = TagMinLength, MaxLength = TagMaxLength });
            }

            if (result.Contains(trimmed))
            {
                throw new DomainException(ContentErrors.TagDuplicate);
            }

            result.Add(trimmed);
        }

        return [.. result];
    }

    /// <summary>2–40 characters, lowercase.</summary>
    public static bool IsValidTag(string tag)
        => tag.Length is >= TagMinLength and <= TagMaxLength
           && string.Equals(tag, tag.ToLowerInvariant(), StringComparison.Ordinal);

    private void EnsureType(ContentType type)
    {
        if (Type != type)
        {
            throw new DomainException(ContentErrors.TypeInvalid);
        }
    }

    private void Touch(Guid actorId, DateTimeOffset now)
    {
        UpdatedAt = now;
        UpdatedBy = actorId;
    }
}
