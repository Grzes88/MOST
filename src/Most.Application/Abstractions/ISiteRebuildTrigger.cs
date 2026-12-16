namespace Most.Application.Abstractions;

/// <summary>
/// Asks for a rebuild of the workspace's static blog after a change readers can see (spec 006b). Call it after
/// <c>SaveChangesAsync</c>. It never blocks or fails the change: the rebuild runs in the background, changes made
/// within a few minutes are joined into one, and without configuration (development, tests) it does nothing.
/// </summary>
public interface ISiteRebuildTrigger
{
    Task RequestAsync(Guid workspaceId, CancellationToken cancellationToken);
}
