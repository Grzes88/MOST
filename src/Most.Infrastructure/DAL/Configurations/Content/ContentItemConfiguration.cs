using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Content;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Content;

internal sealed class ContentItemConfiguration : IEntityTypeConfiguration<ContentItem>
{
    internal const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<ContentItem> builder)
    {
        builder.ToTable("content_items", "content");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(EnumMaxLength).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(ContentItem.TitleMaxLength).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(ContentItem.SlugMaxLength).IsRequired();
        builder.Property(c => c.Summary).HasMaxLength(ContentItem.SummaryMaxLength);
        builder.Property(c => c.Tags).HasColumnType("text[]").IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(EnumMaxLength).IsRequired();
        builder.Property(c => c.SeoTitle).HasMaxLength(ContentItem.SeoTitleMaxLength);
        builder.Property(c => c.SeoDescription).HasMaxLength(ContentItem.SeoDescriptionMaxLength);

        // PostgreSQL's xmin system column as the version for optimistic concurrency (exposed as "version" in the API).
        builder.Property(c => c.Version).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();

        // One JSON document, so the order of ingredients and steps is kept as written.
        builder.OwnsOne(c => c.Recipe, recipe =>
        {
            recipe.ToJson("recipe");
            recipe.Property(r => r.Difficulty).HasConversion<string>();
            recipe.OwnsMany(r => r.Ingredients);
            recipe.OwnsMany(r => r.Steps);
        });

        builder.HasIndex(c => new { c.WorkspaceId, c.Type, c.Slug }).IsUnique();
        builder.HasIndex(c => new { c.WorkspaceId, c.Type, c.UpdatedAt });

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(c => c.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_content_items_workspaces_workspace_id");

        // A category with content cannot be deleted (content.category_in_use); the database guards it too.
        builder.HasOne<ContentCategory>()
            .WithMany()
            .HasForeignKey(c => c.CategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_content_items_content_categories_category_id");

        // An image used as a cover cannot be deleted (content.media_in_use); the database guards it too.
        builder.HasOne(c => c.CoverImage)
            .WithMany()
            .HasForeignKey(c => c.CoverImageId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_content_items_media_assets_cover_image_id");
    }
}
