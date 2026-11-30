namespace Most.Application.Abstractions;

/// <summary>
/// Who is acting in the current request (or background job). Set once, before handlers run.
/// The workspace scope and permission checks are added with workspaces and role permissions (spec 002b/002c).
/// </summary>
public interface IExecutionContext
{
    /// <summary>False for anonymous requests; handlers behind authorization never see that.</summary>
    bool HasActor { get; }

    /// <summary>The acting user. Throws <see cref="InvalidOperationException"/> when there is none (programming error).</summary>
    Actor Actor { get; }

    /// <summary>The actor's preferred language from the profile, or <c>null</c>.</summary>
    string? PreferredLanguage { get; }
}
