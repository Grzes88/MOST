using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.Infrastructure.Auth;

/// <summary>
/// Answers 401 and 403 in the standard error format, translated. A failing requirement can name its own
/// message code through <see cref="AuthorizationFailureReason"/> (e.g. <c>identity.operator_only</c>).
/// </summary>
internal sealed class LocalizedAuthorizationResultHandler(ErrorResponseWriter writer) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            context.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer";
            return writer.WriteAsync(context, StatusCodes.Status401Unauthorized, CommonErrors.Unauthorized);
        }

        if (authorizeResult.Forbidden)
        {
            var code = authorizeResult.AuthorizationFailure?.FailureReasons
                .Select(r => r.Message)
                .FirstOrDefault(m => m.Contains('.', StringComparison.Ordinal))
                ?? CommonErrors.Forbidden;

            return writer.WriteAsync(context, StatusCodes.Status403Forbidden, code);
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
