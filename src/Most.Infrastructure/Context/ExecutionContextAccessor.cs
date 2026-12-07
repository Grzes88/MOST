using Most.Application.Abstractions;
using Most.Core.Enums;

namespace Most.Infrastructure.Context;

/// <summary>Scoped holder of the execution context for the current request or job.</summary>
internal sealed class ExecutionContextAccessor : IExecutionContext
{
    private static readonly IReadOnlySet<(Area, PermissionAction)> NoPermissions = new HashSet<(Area, PermissionAction)>();

    private Actor? _actor;
    private IReadOnlySet<(Area, PermissionAction)> _permissions = NoPermissions;

    public bool HasActor => _actor is not null;

    public Actor Actor => _actor
        ?? throw new InvalidOperationException("No actor in the execution context. The endpoint must require a signed-in user.");

    public WorkspaceScope Workspace { get; private set; } = WorkspaceScope.None;

    public string? PreferredLanguage { get; private set; }

    /// <summary>The current workspace's default language; used only for choosing the response language.</summary>
    public string? WorkspaceLanguage { get; private set; }

    public bool Can(Area area, PermissionAction action)
    {
        if (_actor is null)
        {
            return false;
        }

        if (_actor.Kind == ActorKind.Operator)
        {
            return true;
        }

        return Workspace.IsSet && _permissions.Contains((area, action));
    }

    public void SetUser(UserSnapshot user)
    {
        _actor = new Actor(user.Id, user.IsOperator ? ActorKind.Operator : ActorKind.User, user.DisplayName);
        PreferredLanguage = user.PreferredLanguage;
    }

    public void SetSystem(Guid id, string displayName)
    {
        _actor = new Actor(id, ActorKind.System, displayName);
        PreferredLanguage = null;
    }

    /// <summary>
    /// A reader of the Delivery API: replaces any signed-in user, so public answers never depend on who asks.
    /// No permissions and no profile language.
    /// </summary>
    public void SetAnonymous()
    {
        _actor = new Actor(Guid.Empty, ActorKind.Anonymous, nameof(ActorKind.Anonymous));
        PreferredLanguage = null;
    }

    /// <param name="permissions">What the actor's role allows here (empty for the operator, who may do everything).</param>
    public void SetWorkspace(
        WorkspaceScope workspace,
        string? defaultLanguage,
        IReadOnlySet<(Area, PermissionAction)>? permissions = null)
    {
        Workspace = workspace;
        WorkspaceLanguage = defaultLanguage;
        _permissions = permissions ?? NoPermissions;
    }
}
