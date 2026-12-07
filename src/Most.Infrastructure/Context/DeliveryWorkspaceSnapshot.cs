namespace Most.Infrastructure.Context;

/// <summary>What the Delivery API needs to know about a workspace found by its address; cached for a few minutes.</summary>
internal sealed record DeliveryWorkspaceSnapshot(Guid Id, string Name, bool IsSuspended, bool IsDemo)
{
    /// <summary>Suspended and demo workspaces publish nothing.</summary>
    public bool IsPublic => !IsSuspended && !IsDemo;
}
