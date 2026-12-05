using Most.Core.Common;

namespace Most.IntegrationTests.Isolation;

/// <summary>Test-only workspace data; exists only in <see cref="IsolationTestDbContext"/>, never in the production model.</summary>
public sealed class TestNote : IWorkspaceOwned
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid WorkspaceId { get; init; }

    public string Text { get; init; } = string.Empty;
}
