using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Content;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Content;

internal sealed class ContentCategoryConfiguration : IEntityTypeConfiguration<ContentCategory>
{
    public void Configure(EntityTypeBuilder<ContentCategory> builder)
    {
        builder.ToTable("content_categories", "content");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(ContentItemConfiguration.EnumMaxLength).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(ContentCategory.NameMaxLength).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(ContentCategory.SlugMaxLength).IsRequired();

        builder.HasIndex(c => new { c.WorkspaceId, c.Type, c.Slug }).IsUnique();

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(c => c.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_content_categories_workspaces_workspace_id");
    }
}
