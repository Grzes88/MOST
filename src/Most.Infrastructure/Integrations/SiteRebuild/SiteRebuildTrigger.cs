using Hangfire;
using Hangfire.States;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Integrations.SiteRebuild;

/// <summary>
/// Schedules <see cref="SiteRebuildJob"/> after <see cref="SiteRebuildOptions.Delay"/>, at most one waiting job per
/// workspace: while a job is scheduled or enqueued (also between retries), further changes join it. A change during
/// a running build schedules the next one. A distributed lock in the Hangfire storage makes this safe with several
/// API replicas. Never fails the change that asked for it: problems are logged as warnings.
/// </summary>
internal sealed partial class SiteRebuildTrigger(
    IOptions<SiteRebuildOptions> options,
    IServiceProvider services,
    ILogger<SiteRebuildTrigger> logger) : ISiteRebuildTrigger
{
    /// <summary>Hangfire hash: workspace id → id of its waiting rebuild job.</summary>
    public const string PendingHash = "site-rebuild:pending";

    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(10);

    public Task RequestAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        if (!options.Value.IsConfigured)
        {
            return Task.CompletedTask;
        }

        try
        {
            Schedule(workspaceId);
        }
        catch (Exception exception)
        {
            LogNotScheduled(exception, workspaceId);
        }

        return Task.CompletedTask;
    }

    private void Schedule(Guid workspaceId)
    {
        // Resolved only when configured, so an unconfigured API never touches the Hangfire storage here.
        var storage = services.GetRequiredService<JobStorage>();
        var jobs = services.GetRequiredService<IBackgroundJobClient>();
        var field = workspaceId.ToString();

        using var connection = storage.GetConnection();
        using var _ = connection.AcquireDistributedLock($"site-rebuild:{field}", LockTimeout);

        var waiting = connection.GetAllEntriesFromHash(PendingHash)?.GetValueOrDefault(field);
        if (waiting is not null && IsWaiting(connection.GetStateData(waiting)?.Name))
        {
            return;
        }

        var jobId = jobs.Schedule<SiteRebuildJob>(job => job.RunAsync(workspaceId, CancellationToken.None), options.Value.Delay);

        using var transaction = connection.CreateWriteTransaction();
        transaction.SetRangeInHash(PendingHash, [new KeyValuePair<string, string>(field, jobId)]);
        transaction.Commit();
    }

    private static bool IsWaiting(string? state)
        => state == ScheduledState.StateName || state == EnqueuedState.StateName || state == AwaitingState.StateName;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Site rebuild of workspace {WorkspaceId} could not be scheduled.")]
    private partial void LogNotScheduled(Exception exception, Guid workspaceId);
}
