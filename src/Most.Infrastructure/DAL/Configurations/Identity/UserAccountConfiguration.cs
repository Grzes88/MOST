using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Most.Core.Entities.Identity;
using Most.Infrastructure.Auth;

namespace Most.Infrastructure.DAL.Configurations.Identity;

internal sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("user_accounts", "identity");

        builder.Property(a => a.Id).ValueGeneratedNever();

        // Identity names these indexes in PascalCase; keep the snake_case convention.
        builder.HasIndex(a => a.NormalizedUserName).HasDatabaseName("ix_user_accounts_normalized_user_name");
        builder.HasIndex(a => a.NormalizedEmail).HasDatabaseName("ix_user_accounts_normalized_email");

        // The account cannot exist without its user, and shares its Id.
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<UserAccount>(a => a.Id)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_user_accounts_users_id");
    }
}

internal sealed class UserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder) => builder.ToTable("user_claims", "identity");
}

internal sealed class UserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder) => builder.ToTable("user_logins", "identity");
}

internal sealed class UserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder) => builder.ToTable("user_tokens", "identity");
}