namespace Most.Application.Abstractions;

/// <summary>
/// Who is acting in the current request (or background job), and in which workspace.
/// Set once, before handlers run. Permission checks are added with role permissions (spec 002c).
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
}
