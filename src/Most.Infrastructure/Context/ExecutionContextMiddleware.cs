using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.Infrastructure.Context;

/// <summary>
/// Runs after authentication: turns the token's user id into the actor, with the operator flag and language
/// read from the database. A valid token for a user that no longer exists is answered with 401.
/// </summary>
internal sealed class ExecutionContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        ExecutionContextAccessor accessor,
        UserContextStore users,
        ErrorResponseWriter writer)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var subject = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            var user = Guid.TryParse(subject, out var userId)
                ? await users.GetAsync(userId, context.RequestAborted)
                : null;

            if (user is null)
            {
                await writer.WriteAsync(context, StatusCodes.Status401Unauthorized, CommonErrors.Unauthorized);
                return;
            }

            accessor.SetUser(user);
        }

        await next(context);
    }
}
