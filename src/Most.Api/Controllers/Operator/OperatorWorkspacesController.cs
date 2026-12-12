using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Common;
using Most.Application.Features.Operator.Workspaces.Commands;
using Most.Application.Features.Operator.Workspaces.Models;
using Most.Application.Features.Operator.Workspaces.Queries;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Operator;

[ApiController]
[Route("api/operator/workspaces")]
public sealed class OperatorWorkspacesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresOperator]
    public Task<PagedResult<WorkspaceListItemDto>> GetWorkspaces([FromQuery] GetWorkspaces.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpGet("by-slug/{slug}")]
    [RequiresOperator]
    public Task<WorkspaceListItemDto> GetWorkspaceBySlug(string slug, CancellationToken ct)
        => sender.Send(new GetWorkspaceBySlug.Query(slug), ct);

    [HttpPost]
    [RequiresOperator]
    public async Task<ActionResult<Guid>> CreateWorkspace(CreateWorkspace.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPut("{id:guid}/site/domain")]
    [RequiresOperator]
    public async Task<IActionResult> ChangeSiteDomain(Guid id, ChangeWorkspaceSiteDomain.Command command, CancellationToken ct)
    {
        // The workspace comes from the route, never from the body.
        await sender.Send(command with { WorkspaceId = id }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/suspend")]
    [RequiresOperator]
    public async Task<IActionResult> SuspendWorkspace(Guid id, CancellationToken ct)
    {
        await sender.Send(new SuspendWorkspace.Command(id), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/resume")]
    [RequiresOperator]
    public async Task<IActionResult> ResumeWorkspace(Guid id, CancellationToken ct)
    {
        await sender.Send(new ResumeWorkspace.Command(id), ct);
        return NoContent();
    }
}
