using Microsoft.AspNetCore.Authorization;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Infrastructure.Auth;

internal sealed class OperatorRequirement : IAuthorizationRequirement;

/// <summary>Checks the operator flag from the execution context (database), never from token claims.</summary>
internal sealed class OperatorRequirementHandler(IExecutionContext context) : AuthorizationHandler<OperatorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext authorization, OperatorRequirement requirement)
    {
        if (context is { HasActor: true, Actor.Kind: ActorKind.Operator })
        {
            authorization.Succeed(requirement);
        }
        else
        {
            authorization.Fail(new AuthorizationFailureReason(this, IdentityErrors.OperatorOnly));
        }

        return Task.CompletedTask;
    }
}
