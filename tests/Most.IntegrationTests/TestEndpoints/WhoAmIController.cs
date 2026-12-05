using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Abstractions;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>Test-only: shows the execution context the API built for the request.</summary>
[ApiController]
[Route("api/test/whoami")]
public sealed class WhoAmIController(IExecutionContext context) : ControllerBase
{
    [HttpGet]
    [Authorize]
    public Actor Get() => context.Actor;
}
