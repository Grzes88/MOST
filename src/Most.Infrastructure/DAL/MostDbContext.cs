using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Entities.Workspaces;
using Most.Infrastructure.Auth;

namespace Most.Infrastructure.DAL;

public sealed class MostDbContext(DbContextOptions<MostDbContext> options)
    : IdentityUserContext<UserAccount, Guid>(options), IAppDbContext
{
    // Identity's base class already has Users (accounts), so the domain users are exposed explicitly.
    DbSet<User> IAppDbContext.Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<WorkspaceMembership> WorkspaceMemberships => Set<WorkspaceMembership>();

    Task<bool> IAppDbContext.CanConnectAsync(CancellationToken cancellationToken)
        => Database.CanConnectAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own model first, then our configurations rename its tables into the identity schema.
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(MostDbContext).Assembly);
    }
}
