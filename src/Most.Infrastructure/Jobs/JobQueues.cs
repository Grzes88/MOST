namespace Most.Infrastructure.Jobs;

/// <summary>The three Hangfire queues (docs/vision.md, rule 9). A new queue needs a decision in docs/adr/.</summary>
public static class JobQueues
{
    public const string Default = "default";
    public const string Publishing = "publishing";
    public const string Video = "video";

    public static readonly string[] All = [Default, Publishing, Video];
}
