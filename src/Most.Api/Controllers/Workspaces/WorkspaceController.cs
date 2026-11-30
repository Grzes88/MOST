using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Workspaces.Workspaces.Commands;
using Most.Application.Features.Workspaces.Workspaces.Models;
using Most.Application.Features.Workspaces.Workspaces.Queries;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Workspaces;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}")]
public sealed class WorkspaceController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Settings, PermissionAction.View)]
    public Task<WorkspaceDto> GetWorkspace(CancellationToken ct)
        => sender.Send(new GetWorkspace.Query(), ct);

    [HttpPut]
    [RequiresPermission(Area.Settings, PermissionAction.Edit)]
    public async Task<IActionResult> UpdateWorkspace(UpdateWorkspace.Command command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
