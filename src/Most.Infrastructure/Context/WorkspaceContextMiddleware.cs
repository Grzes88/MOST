using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.Infrastructure.Context;

/// <summary>
/// For routes with <c>{workspaceId}</c> (<c>api/workspaces/{workspaceId}/...</c>): sets the workspace scope
/// or stops the request. Runs after routing (route values) and after the actor is known, before authorization.
/// </summary>
internal sealed class WorkspaceContextMiddleware(RequestDelegate next)
{
    public const string RouteParameter = "workspaceId";

    public async Task InvokeAsync(
        HttpContext context,
        ExecutionContextAccessor execution,
        WorkspaceAccessStore store,
        ErrorResponseWriter writer)
    {
        // No actor: authorization answers 401 later. No workspace in the route: nothing to set.
        if (!execution.HasActor || !TryGetWorkspaceId(context, out var workspaceId))
        {
            await next(context);
            return;
        }

        var ct = context.RequestAborted;
        var workspace = await store.GetWorkspaceAsync(workspaceId, ct);

        // Decided per request from the actor, never cached: losing the operator flag acts immediately.
        var isOperator = execution.Actor.Kind == ActorKind.Operator;

        if (workspace is null)
        {
            // Only the operator learns that the workspace does not exist.
            await (isOperator
                ? writer.WriteAsync(context, StatusCodes.Status404NotFound, CommonErrors.NotFound, NotFoundArguments(workspaceId))
                : writer.WriteAsync(context, StatusCodes.Status403Forbidden, WorkspacesErrors.WorkspaceAccessDenied));
            return;
        }

        WorkspaceRole role;
        if (isOperator)
        {
            // The operator works in every workspace as owner, also when it is suspended.
            role = WorkspaceRole.Owner;
        }
        else
        {
            var memberRole = await store.GetMemberRoleAsync(workspaceId, execution.Actor.Id, ct);
            if (memberRole is null)
            {
                await writer.WriteAsync(context, StatusCodes.Status403Forbidden, WorkspacesErrors.WorkspaceAccessDenied);
                return;
            }

            if (workspace.IsSuspended)
            {
                await writer.WriteAsync(context, StatusCodes.Status403Forbidden, WorkspacesErrors.WorkspaceSuspended);
                return;
            }

            role = memberRole.Value;
        }

        // The operator may do everything, so only members need their role's permissions.
        var permissions = isOperator ? null : await store.GetAllowedAsync(role, ct);

        execution.SetWorkspace(new WorkspaceScope(workspace.Id, workspace.Name, role), workspace.DefaultLanguage, permissions);
        await next(context);
    }

    private static bool TryGetWorkspaceId(HttpContext context, out Guid workspaceId)
    {
        workspaceId = Guid.Empty;
        return context.GetRouteValue(RouteParameter) is { } value
            && Guid.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), out workspaceId);
    }

    private static Dictionary<string, object?> NotFoundArguments(Guid workspaceId)
        => new() { ["Resource"] = new MessageCode(ResourceNames.Workspace), ["Key"] = workspaceId };
}
