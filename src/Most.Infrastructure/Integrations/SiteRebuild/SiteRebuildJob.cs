using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Most.Infrastructure.DAL;
using Most.Infrastructure.Jobs;

namespace Most.Infrastructure.Integrations.SiteRebuild;

/// <summary>
/// Starts the blog workflow for one workspace. Failures other than a refused token are retried by Hangfire
/// (3 attempts); a refused token is logged by <see cref="GitHubWorkflowClient"/> and not retried.
/// </summary>
public sealed class SiteRebuildJob(MostDbContext db, GitHubWorkflowClient github, IOptions<SiteRebuildOptions> options)
{
    public const int RetryAttempts = 3;

    [Queue(JobQueues.Default)]
    [AutomaticRetry(Attempts = RetryAttempts)]
    public async Task RunAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        if (!options.Value.IsConfigured)
        {
            return;
        }

        // Workspaces are not workspace-owned: no workspace context is needed here.
        var workspace = await db.Workspaces
            .AsNoTracking()
            .Where(w => w.Id == workspaceId)
            .Select(w => new { w.Slug, w.IsDemo, w.IsSuspended })
            .FirstOrDefaultAsync(cancellationToken);

        // A demo or suspended workspace has no public blog (Delivery answers 404), so there is nothing to build.
        if (workspace is null || workspace.IsDemo || workspace.IsSuspended)
        {
            return;
        }

        await github.DispatchAsync(workspace.Slug, cancellationToken);
    }
}
