using Most.Core.Enums;

namespace Most.Application.Abstractions;

/// <summary>
/// The workspace the current request works in, with the actor's role there.
/// Outside a workspace route it is <see cref="None"/>: reading its values is a programming error and throws.
/// </summary>
public sealed class WorkspaceScope
{
    public static readonly WorkspaceScope None = new();

    private readonly Guid? _id;
    private readonly string? _name;
    private readonly WorkspaceRole? _role;

    public WorkspaceScope(Guid id, string name, WorkspaceRole role)
    {
        _id = id;
        _name = name;
        _role = role;
    }

    private WorkspaceScope()
    {
    }

    public bool IsSet => _id.HasValue;

    public Guid Id => _id ?? throw NotInWorkspace();

    public string Name => _name ?? throw NotInWorkspace();

    public WorkspaceRole Role => _role ?? throw NotInWorkspace();

    private static InvalidOperationException NotInWorkspace()
        => new("No workspace in the execution context. Only requests on api/workspaces/{workspaceId}/... have one.");
}
