namespace Most.Infrastructure.Context;

/// <summary>Workspace data the execution context needs, cached for a few minutes.</summary>
internal sealed record WorkspaceSnapshot(Guid Id, string Name, bool IsSuspended, string DefaultLanguage);
