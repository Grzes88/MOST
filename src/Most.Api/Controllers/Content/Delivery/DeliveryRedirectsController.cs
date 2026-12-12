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

/// <summary>Old slugs of visible content and their current slugs, for the blog's 301 rules (docs/api/delivery.md).</summary>
[ApiController]
[Route("api/delivery/{workspaceSlug}/redirects")]
[EnableRateLimiting(RateLimitPolicies.Delivery)]
[DisableCors]
[DeliveryCache]
public sealed class DeliveryRedirectsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResult<DeliverySlugRedirectDto>> GetRedirects([FromQuery] GetDeliveryRedirects.Query query, CancellationToken ct)
        => sender.Send(query, ct);
}
