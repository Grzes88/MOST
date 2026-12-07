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

/// <summary>Public categories with the number of visible recipes (docs/api/delivery.md).</summary>
[ApiController]
[Route("api/delivery/{workspaceSlug}/categories")]
[EnableRateLimiting(RateLimitPolicies.Delivery)]
[DisableCors]
[DeliveryCache]
public sealed class DeliveryCategoriesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResult<DeliveryCategoryDto>> GetCategories([FromQuery] GetDeliveryCategories.Query query, CancellationToken ct)
        => sender.Send(query, ct);
}
