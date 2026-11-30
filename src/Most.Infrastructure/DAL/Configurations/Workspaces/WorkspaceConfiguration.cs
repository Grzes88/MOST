using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Workspaces;

internal sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.ToTable("workspaces", "workspaces");

        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.Name).HasMaxLength(Workspace.NameMaxLength).IsRequired();
        builder.Property(w => w.Slug).HasMaxLength(Workspace.SlugMaxLength).IsRequired();
        builder.Property(w => w.Industry).HasMaxLength(Workspace.IndustryMaxLength);
        builder.Property(w => w.DefaultLanguage).HasMaxLength(Workspace.LanguageMaxLength).IsRequired();

        builder.HasIndex(w => w.Slug).IsUnique();
    }
}
