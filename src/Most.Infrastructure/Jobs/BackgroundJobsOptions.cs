using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Jobs;

/// <summary>
/// Hangfire (<c>BackgroundJobs</c> section). The database is small (B1ms), so few workers and a calm polling
/// interval: background work is rare (blog rebuilds) and may wait a few seconds.
/// </summary>
public sealed class BackgroundJobsOptions
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>Database schema of Hangfire's tables.</summary>
    [Required(AllowEmptyStrings = false)]
    [RegularExpression("^[a-z_][a-z0-9_]*$")]
    public string Schema { get; set; } = "hangfire";

    [Range(1, 4)]
    public int WorkerCount { get; set; } = 2;

    /// <summary>How often the server looks for enqueued and scheduled jobs.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Whether this process runs jobs. Off only where nothing should touch the database at startup (the health test
    /// without a database); jobs are still enqueued and wait for a server.
    /// </summary>
    public bool ServerEnabled { get; set; } = true;
}
