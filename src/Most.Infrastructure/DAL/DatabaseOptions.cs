namespace Most.Infrastructure.DAL;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending migrations when the app starts. Only for local development and tests.</summary>
    public bool MigrateOnStartup { get; init; }
}
