using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;

namespace Most.Infrastructure.Context;

/// <summary>
/// For the public Delivery API (<c>api/delivery/{workspaceSlug}/...</c>): the reader is anonymous and the workspace
/// comes from the address. Handlers then run ordinary queries under the workspace filter. An unknown, suspended or
/// demo workspace gets the same 404 as a draft or a missing recipe (<see cref="ContentErrors.DeliveryNotFound"/>).
/// Runs after the rate limiter (unknown addresses count too) and before authorization.
/// </summary>
internal sealed class DeliveryContextMiddleware(RequestDelegate next)
{
    public const string RouteParameter = "workspaceSlug";

    public async Task InvokeAsync(
        HttpContext context,
        ExecutionContextAccessor execution,
        DeliveryWorkspaceStore store,
        ErrorResponseWriter writer)
    {
        if (context.GetRouteValue(RouteParameter) is not { } value)
        {
            await next(context);
            return;
        }

        // Public answers never depend on who asks; a token sent along is ignored.
        execution.SetAnonymous();

        // Errors (also those written later by the exception middleware, which clears headers) must not be cached.
        context.Response.OnStarting(() =>
        {
            if (context.Response.StatusCode >= StatusCodes.Status400BadRequest)
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });

        var workspace = await ResolveAsync(context, Convert.ToString(value, CultureInfo.InvariantCulture), store);
        if (workspace is null)
        {
            await writer.WriteAsync(context, StatusCodes.Status404NotFound, ContentErrors.DeliveryNotFound);
            return;
        }

        // No role and no permissions: the anonymous reader may do nothing but read published content.
        // The workspace language is not set, so the language of a 404 cannot tell workspaces apart.
        execution.SetWorkspace(new WorkspaceScope(workspace.Id, workspace.Name, WorkspaceRole.Viewer), defaultLanguage: null);
        await next(context);
    }

    /// <summary>The one place that decides which workspace a Delivery request reads; spec 006 adds the domain here.</summary>
    private static async Task<DeliveryWorkspaceSnapshot?> ResolveAsync(
        HttpContext context,
        string? slug,
        DeliveryWorkspaceStore store)
    {
        var workspace = slug is null ? null : await store.GetBySlugAsync(slug, context.RequestAborted);
        return workspace is { IsPublic: true } ? workspace : null;
    }
}
