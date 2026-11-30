using Microsoft.AspNetCore.Authorization;
using Most.Core.Enums;

namespace Most.Infrastructure.Auth;

/// <summary>
/// The action needs <see cref="Action"/> in <see cref="Area"/> of the workspace from the route
/// (<c>context.Can(area, action)</c>); otherwise 403 <c>workspaces.permission_denied</c>. Requires a signed-in user.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = true)]
public sealed class RequiresPermissionAttribute(Area area, PermissionAction action)
    : AuthorizeAttribute, IAuthorizationRequirementData
{
    public Area Area { get; } = area;

    public PermissionAction Action { get; } = action;

    public IEnumerable<IAuthorizationRequirement> GetRequirements()
    {
        yield return new PermissionRequirement(Area, Action);
    }
}
