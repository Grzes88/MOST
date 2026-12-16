using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Workspaces;

internal sealed class WorkspaceSiteConfiguration : IEntityTypeConfiguration<WorkspaceSite>
{
    public void Configure(EntityTypeBuilder<WorkspaceSite> builder)
    {
        builder.ToTable("workspace_sites", "workspaces");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.DisplayName).HasMaxLength(WorkspaceSite.DisplayNameMaxLength).IsRequired();
        builder.Property(s => s.Tagline).HasMaxLength(WorkspaceSite.TaglineMaxLength);
        builder.Property(s => s.AccentColor).HasMaxLength(WorkspaceSite.AccentColorLength).IsRequired();
        builder.Property(s => s.ContactEmail).HasMaxLength(WorkspaceSite.ContactEmailMaxLength);
        builder.Property(s => s.YouTubeUrl).HasMaxLength(WorkspaceSite.SocialLinkMaxLength).HasColumnName("youtube_url");
        builder.Property(s => s.InstagramUrl).HasMaxLength(WorkspaceSite.SocialLinkMaxLength);
        builder.Property(s => s.FacebookUrl).HasMaxLength(WorkspaceSite.SocialLinkMaxLength);
        builder.Property(s => s.TikTokUrl).HasMaxLength(WorkspaceSite.SocialLinkMaxLength).HasColumnName("tiktok_url");
        builder.Property(s => s.PinterestUrl).HasMaxLength(WorkspaceSite.SocialLinkMaxLength);
        builder.Property(s => s.About).HasMaxLength(WorkspaceSite.AboutMaxLength);
        builder.Property(s => s.PrivacyPolicy).HasMaxLength(WorkspaceSite.PrivacyPolicyMaxLength);
        builder.Property(s => s.Domain).HasMaxLength(WorkspaceSite.DomainMaxLength);
        builder.Ignore(s => s.SocialLinks);

        // One row per workspace; a domain points at one workspace only (NULLs do not collide in PostgreSQL).
        builder.HasIndex(s => s.WorkspaceId).IsUnique();
        builder.HasIndex(s => s.Domain).IsUnique();

        builder.HasOne<Workspace>()
            .WithOne()
            .HasForeignKey<WorkspaceSite>(s => s.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_workspace_sites_workspaces_workspace_id");
    }
}
