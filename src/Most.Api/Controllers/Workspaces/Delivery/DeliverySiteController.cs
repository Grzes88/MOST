using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Most.Application.Features.Workspaces.Delivery.Models;
using Most.Application.Features.Workspaces.Delivery.Queries;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Hosting;

namespace Most.Api.Controllers.Workspaces.Delivery;

/// <summary>Public settings of the workspace's blog (docs/api/delivery.md).</summary>
[ApiController]
[Route("api/delivery/{workspaceSlug}/site")]
[EnableRateLimiting(RateLimitPolicies.Delivery)]
[DisableCors]
[DeliveryCache]
public sealed class DeliverySiteController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<DeliverySiteDto> GetSite(CancellationToken ct)
        => sender.Send(new GetDeliverySite.Query(), ct);
}
