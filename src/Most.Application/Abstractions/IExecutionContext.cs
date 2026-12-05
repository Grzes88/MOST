using Most.Core.Enums;

namespace Most.Application.Abstractions;

/// <summary>
/// Who is acting in the current request (or background job), in which workspace, and what they may do there.
/// Set once, before handlers run.
/// </summary>
public interface IExecutionContext
{
    /// <summary>False for anonymous requests; handlers behind authorization never see that.</summary>
    bool HasActor { get; }

    /// <summary>The acting user. Throws <see cref="InvalidOperationException"/> when there is none (programming error).</summary>
    Actor Actor { get; }

    /// <summary>The current workspace, or <see cref="WorkspaceScope.None"/> outside workspace routes.</summary>
    WorkspaceScope Workspace { get; }

    /// <summary>The actor's preferred language from the profile, or <c>null</c>.</summary>
    string? PreferredLanguage { get; }

    /// <summary>
    /// Whether the actor may do <paramref name="action"/> in <paramref name="area"/> of the current workspace.
    /// The operator may do everything; anyone else needs a workspace and their role's permission.
    /// </summary>
    bool Can(Area area, PermissionAction action);
}
