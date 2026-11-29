using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Most.Application.Abstractions;

public interface IAppDbContext
{
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
