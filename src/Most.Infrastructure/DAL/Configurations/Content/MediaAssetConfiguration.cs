using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Content;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Content;

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("media_assets", "content");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.ContentType).HasMaxLength(MediaAsset.ContentTypeMaxLength).IsRequired();
        builder.Property(m => m.AltText).HasMaxLength(MediaAsset.AltTextMaxLength);
        builder.Property(m => m.BlobPath).HasMaxLength(MediaAsset.BlobPathMaxLength).IsRequired();

        builder.HasIndex(m => new { m.WorkspaceId, m.CreatedAt });

        // Files of a deleted workspace stay in the container; deleting workspaces is not offered yet (spec 002).
        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(m => m.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_media_assets_workspaces_workspace_id");
    }
}
