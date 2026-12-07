using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Most.Application.Common;
using Most.Application.Features.Content.Delivery.Models;
using Most.Application.Features.Content.Delivery.Queries;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Hosting;

namespace Most.Api.Controllers.Content.Delivery;

/// <summary>
/// Public, read-only recipes for fronts (docs/api/delivery.md). The workspace comes from the address and the reader
/// is anonymous (<c>DeliveryContextMiddleware</c>); queries run under the workspace filter like everywhere else.
/// No CORS: fronts call it from their server.
/// </summary>
[ApiController]
[Route("api/delivery/{workspaceSlug}/recipes")]
[EnableRateLimiting(RateLimitPolicies.Delivery)]
[DisableCors]
[DeliveryCache]
public sealed class DeliveryRecipesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResult<DeliveryRecipeListItemDto>> GetRecipes([FromQuery] GetDeliveryRecipes.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    /// <summary>An old slug answers 301 with <c>Location</c> of the current address and <c>redirectTo</c> in the body.</summary>
    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<DeliveryRecipeDto>> GetRecipe(string slug, CancellationToken ct)
    {
        var lookup = await sender.Send(new GetDeliveryRecipe.Query(slug), ct);
        if (lookup.RedirectTo is not { } current)
        {
            return lookup.Recipe!;
        }

        Response.Headers.Location = Url.Action(nameof(GetRecipe), new { workspaceSlug = RouteData.Values["workspaceSlug"], slug = current });
        return StatusCode(StatusCodes.Status301MovedPermanently, new DeliveryRedirectDto(current));
    }

    [HttpGet("{slug}/related")]
    [AllowAnonymous]
    public Task<IReadOnlyList<DeliveryRecipeListItemDto>> GetRelatedRecipes(
        string slug,
        [FromQuery] int limit = GetDeliveryRelatedRecipes.DefaultLimit,
        CancellationToken ct = default)
        => sender.Send(new GetDeliveryRelatedRecipes.Query(slug, limit), ct);
}
