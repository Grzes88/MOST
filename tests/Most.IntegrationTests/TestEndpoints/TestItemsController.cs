using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>Registered only in integration tests through <see cref="MostApiFactory"/>.</summary>
[ApiController]
[Route("api/test/items")]
public sealed class TestItemsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public Task<int> GetTestItems([FromQuery] GetTestItems.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public Task<Guid> GetTestItem(Guid id, CancellationToken ct)
        => sender.Send(new GetTestItem.Query(id), ct);

    /// <summary>No attribute on purpose: the fallback policy must require a signed-in user.</summary>
    [HttpGet("protected")]
    public string GetProtected() => "ok";
}
