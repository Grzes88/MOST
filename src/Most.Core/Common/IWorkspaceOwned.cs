namespace Most.Core.Common;

/// <summary>
/// An entity that belongs to one workspace. MostDbContext gives every such entity a global filter on the
/// current workspace; querying it outside a workspace fails instead of returning data of all workspaces.
/// </summary>
public interface IWorkspaceOwned
{
    Guid WorkspaceId { get; }
}
