using System.Linq.Expressions;
using Most.Core.Entities.Workspaces;

namespace Most.Application.Features.Operator.Workspaces.Models;

public sealed record WorkspaceListItemDto(
    Guid Id,
    string Name,
    string Slug,
    string? Industry,
    string DefaultLanguage,
    bool IsDemo,
    bool IsSuspended,
    DateTimeOffset CreatedAt)
{
    public static Expression<Func<Workspace, WorkspaceListItemDto>> AsDto =>
        w => new WorkspaceListItemDto(w.Id, w.Name, w.Slug, w.Industry, w.DefaultLanguage, w.IsDemo, w.IsSuspended, w.CreatedAt);
}
