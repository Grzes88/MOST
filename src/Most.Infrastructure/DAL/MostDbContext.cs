using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;

namespace Most.Infrastructure.DAL;

public sealed class MostDbContext(DbContextOptions<MostDbContext> options) : DbContext(options), IAppDbContext
{
    Task<bool> IAppDbContext.CanConnectAsync(CancellationToken cancellationToken)
        => Database.CanConnectAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MostDbContext).Assembly);
    }
}
