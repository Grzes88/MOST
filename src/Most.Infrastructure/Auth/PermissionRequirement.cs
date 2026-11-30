using Microsoft.AspNetCore.Authorization;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Infrastructure.Auth;

internal sealed record PermissionRequirement(Area Area, PermissionAction Action) : IAuthorizationRequirement;

/// <summary>Checks the permission in the execution context, which the workspace middleware filled for this route.</summary>
internal sealed class PermissionRequirementHandler(IExecutionContext context) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext authorization, PermissionRequirement requirement)
    {
        if (context.Can(requirement.Area, requirement.Action))
        {
            authorization.Succeed(requirement);
        }
        else
        {
            authorization.Fail(new AuthorizationFailureReason(this, WorkspacesErrors.PermissionDenied));
        }

        return Task.CompletedTask;
    }
}
