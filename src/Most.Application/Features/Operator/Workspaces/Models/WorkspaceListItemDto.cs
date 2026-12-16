using System.Linq.Expressions;
using Most.Core.Entities.Workspaces;

namespace Most.Application.Features.Operator.Workspaces.Models;

/// <param name="SiteDomain">Domain of the workspace's blog (set by the operator), or null.</param>
public sealed record WorkspaceListItemDto(
    Guid Id,
    string Name,
    string Slug,
    string? Industry,
    string DefaultLanguage,
    bool IsDemo,
    bool IsSuspended,
    DateTimeOffset CreatedAt,
    string? SiteDomain)
{
    /// <param name="sites">Site settings of all workspaces (the operator reads across workspaces).</param>
    public static Expression<Func<Workspace, WorkspaceListItemDto>> AsDto(IQueryable<WorkspaceSite> sites) =>
        w => new WorkspaceListItemDto(
            w.Id,
            w.Name,
            w.Slug,
            w.Industry,
            w.DefaultLanguage,
            w.IsDemo,
            w.IsSuspended,
            w.CreatedAt,
            sites.Where(s => s.WorkspaceId == w.Id).Select(s => s.Domain).FirstOrDefault());
}
