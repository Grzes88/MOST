using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Platform.Health.Models;
using Most.Application.Features.Platform.Health.Queries;

namespace Most.Api.Controllers.Platform;

[ApiController]
[Route("api/health")]
public sealed class HealthController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<HealthDto> GetHealth(CancellationToken ct)
        => sender.Send(new GetHealth.Query(), ct);
}
