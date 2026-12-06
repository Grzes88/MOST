using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Content;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Content;

internal sealed class ContentSlugRedirectConfiguration : IEntityTypeConfiguration<ContentSlugRedirect>
{
    public void Configure(EntityTypeBuilder<ContentSlugRedirect> builder)
    {
        builder.ToTable("content_slug_redirects", "content");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Type).HasConversion<string>().HasMaxLength(ContentItemConfiguration.EnumMaxLength).IsRequired();
        builder.Property(r => r.OldSlug).HasMaxLength(ContentItem.SlugMaxLength).IsRequired();

        builder.HasIndex(r => new { r.WorkspaceId, r.Type, r.OldSlug }).IsUnique();

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(r => r.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_content_slug_redirects_workspaces_workspace_id");

        builder.HasOne<ContentItem>()
            .WithMany()
            .HasForeignKey(r => r.ContentItemId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_content_slug_redirects_content_items_content_item_id");
    }
}
