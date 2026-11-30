using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Workspaces;

namespace Most.Infrastructure.DAL.Configurations.Workspaces;

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions", "workspaces");

        builder.HasKey(p => new { p.Role, p.Area, p.Action });
        builder.Property(p => p.Role).HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(p => p.Area).HasConversion<string>().HasMaxLength(EnumMaxLength);
        builder.Property(p => p.Action).HasConversion<string>().HasMaxLength(EnumMaxLength);

        // The default matrix from spec 002, written by the migration; the operator changes it through the API.
        builder.HasData(DefaultRolePermissions.All.Select(p => new
        {
            p.Role,
            p.Area,
            p.Action,
            p.IsAllowed
        }));
    }
}
