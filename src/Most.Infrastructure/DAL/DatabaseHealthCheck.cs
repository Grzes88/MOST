using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Most.Infrastructure.DAL;

/// <summary>Readiness: the database accepts connections. The result carries no details (the endpoint is public).</summary>
internal sealed class DatabaseHealthCheck(MostDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus);
}
