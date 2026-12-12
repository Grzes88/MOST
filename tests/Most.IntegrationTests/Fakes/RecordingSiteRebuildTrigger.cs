using System.Collections.Concurrent;
using Most.Application.Abstractions;

namespace Most.IntegrationTests.Fakes;

/// <summary>Stands in for the real trigger in the shared test host: records which workspaces asked for a rebuild.</summary>
public sealed class RecordingSiteRebuildTrigger : ISiteRebuildTrigger
{
    private readonly ConcurrentQueue<Guid> _requests = new();

    public Task RequestAsync(Guid workspaceId, CancellationToken cancellationToken)
    {
        _requests.Enqueue(workspaceId);
        return Task.CompletedTask;
    }

    public int CountFor(Guid workspaceId) => _requests.Count(id => id == workspaceId);
}
